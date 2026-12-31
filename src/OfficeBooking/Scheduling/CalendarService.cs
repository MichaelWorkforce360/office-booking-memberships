using Microsoft.EntityFrameworkCore;
using OfficeBooking.Data;
using OfficeBooking.Domain;

namespace OfficeBooking.Scheduling;

public enum EntryKind
{
    Booking,
    Unavailable,
}

/// <summary>
/// A booking or unavailable period as one user may see it. Other people's private bookings have no title, and
/// organizer names are hidden from employees when the organisation has chosen so. Notes are never included.
/// </summary>
public sealed record CalendarEntry(
    EntryKind Kind,
    int Id,
    int? ResourceId,
    DateTime StartUtc,
    DateTime EndUtc,
    string? Title,
    string? OrganizerName,
    bool IsOwn,
    bool CanEdit,
    int? SeriesId);

public enum Availability
{
    Available,
    Busy,
    Unavailable,
    Closed,
}

/// <summary>A free or busy part of a resource's opening hours on one day, in local minutes.</summary>
public sealed record DaySegment(int StartMinute, int EndMinute, bool Free);

public sealed record ResourceAvailability(
    Resource Resource,
    Availability Status,
    string? Reason,
    int? FreeFromMinute,
    IReadOnlyList<DaySegment> Day);

public sealed record FindQuery
{
    public DateOnly Date { get; init; }

    public int StartMinute { get; init; }

    public int EndMinute { get; init; }

    public ResourceType? Type { get; init; }

    public int MinCapacity { get; init; } = 1;

    public IReadOnlyCollection<int> EquipmentIds { get; init; } = [];

    public string? Search { get; init; }
}

/// <summary>Read-only queries for the calendars, the resource search and the user's own bookings.</summary>
public sealed class CalendarService(IDbContextFactory<BookingDbContext> dbFactory, SettingsService settings)
{
    public async Task<List<Resource>> ResourcesAsync(
        bool includeInactive = false, bool memberships = false, bool all = false, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Resources.AsNoTracking().Include(r => r.Equipment)
            .Where(r => includeInactive || r.IsActive)
            // By default the resources booked by the hour; offices and virtual mail have their own page.
            .Where(r => all || ResourceTypeExtensions.MembershipTypes.Contains(r.Type) == memberships)
            .OrderBy(r => r.Type).ThenBy(r => r.Name)
            .ToListAsync(ct);
    }

    public async Task<List<EquipmentItem>> EquipmentAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Equipment.AsNoTracking().Include(e => e.Resources).OrderBy(e => e.Name).ToListAsync(ct);
    }

    /// <summary>Bookings and unavailable periods that overlap the local dates [from, to).</summary>
    public async Task<List<CalendarEntry>> EntriesAsync(
        Actor actor, DateOnly from, DateOnly to, IReadOnlyCollection<int>? resourceIds = null, CancellationToken ct = default)
    {
        var snapshot = settings.Current;
        var start = snapshot.Clock.DayRange(from).Start;
        var end = snapshot.Clock.DayRange(to.AddDays(-1)).End;
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var bookings = db.Bookings.AsNoTracking().Include(b => b.Organizer)
            .Where(b => b.Status == BookingStatus.Active && b.StartUtc < end && start < b.EndUtc);
        var periods = db.UnavailablePeriods.AsNoTracking().Where(p => p.StartUtc < end && start < p.EndUtc);
        if (resourceIds is not null)
        {
            bookings = bookings.Where(b => resourceIds.Contains(b.ResourceId));
            periods = periods.Where(p => p.ResourceId == null || resourceIds.Contains(p.ResourceId.Value));
        }

        var entries = (await bookings.OrderBy(b => b.StartUtc).ToListAsync(ct)).Select(b => View(actor, snapshot.Settings, b)).ToList();
        entries.AddRange((await periods.ToListAsync(ct)).Select(p =>
            new CalendarEntry(EntryKind.Unavailable, p.Id, p.ResourceId, p.StartUtc, p.EndUtc, p.Reason, null, false, false, null)));
        return entries.OrderBy(e => e.StartUtc).ToList();
    }

    /// <summary>
    /// The user's own active bookings that have not ended: the one rule behind the upcoming list of the My bookings page,
    /// the numbers of the suite dashboard and its "Today", so that they cannot differ.
    /// </summary>
    public static IQueryable<Booking> Upcoming(BookingDbContext db, int userId, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Bookings.AsNoTracking().Where(b => b.OrganizerId == userId && b.Status == BookingStatus.Active && b.EndUtc > utcNow);
    }

    /// <summary>The user's own active bookings, upcoming (or ongoing) or past.</summary>
    public async Task<List<Booking>> MyBookingsAsync(Actor actor, bool upcoming, int limit = 200, CancellationToken ct = default)
    {
        var now = settings.Clock.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = upcoming
            ? Upcoming(db, actor.UserId, now).OrderBy(b => b.StartUtc)
            : db.Bookings.AsNoTracking().Where(b => b.OrganizerId == actor.UserId && b.Status == BookingStatus.Active && b.EndUtc <= now)
                .OrderByDescending(b => b.StartUtc);
        return await query.Include(b => b.Resource).Take(limit).ToListAsync(ct);
    }

    /// <summary>A booking with everything a details page needs, or null if the user may not see its details.</summary>
    public async Task<Booking?> BookingAsync(Actor actor, int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var booking = await db.Bookings.AsNoTracking()
            .Include(b => b.Resource).Include(b => b.Organizer).Include(b => b.Series).Include(b => b.CancelledBy)
            .SingleOrDefaultAsync(b => b.Id == id, ct);
        return booking is not null && (actor.IsAdmin || booking.OrganizerId == actor.UserId) ? booking : null;
    }

    /// <summary>Resources that match the filters, with their availability for the requested time.</summary>
    public async Task<List<ResourceAvailability>> FindAsync(FindQuery query, CancellationToken ct = default)
    {
        var snapshot = settings.Current;
        var clock = snapshot.Clock;
        var hours = snapshot.HoursOn(query.Date);
        var (dayStart, dayEnd) = clock.DayRange(query.Date);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var resources = db.Resources.AsNoTracking().Include(r => r.Equipment)
            .Where(r => r.IsActive && r.Capacity >= query.MinCapacity)
            .Where(r => !ResourceTypeExtensions.MembershipTypes.Contains(r.Type));
        if (query.Type is { } type)
        {
            resources = resources.Where(r => r.Type == type);
        }
        foreach (var equipmentId in query.EquipmentIds)
        {
            resources = resources.Where(r => r.Equipment.Any(e => e.Id == equipmentId));
        }
        var list = await resources.ToListAsync(ct);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            list = list.Where(r => r.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || (r.Location?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false)
                || (r.NameZh?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false)
                || (r.LocationZh?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false)).ToList();
        }

        var ids = list.Select(r => r.Id).ToList();
        var busy = await db.Bookings.AsNoTracking()
            .Where(b => ids.Contains(b.ResourceId) && b.Status == BookingStatus.Active && b.StartUtc < dayEnd && dayStart < b.EndUtc)
            .Select(b => new { b.ResourceId, b.StartUtc, b.EndUtc })
            .ToListAsync(ct);
        var periods = await db.UnavailablePeriods.AsNoTracking()
            .Where(p => (p.ResourceId == null || ids.Contains(p.ResourceId.Value)) && p.StartUtc < dayEnd && dayStart < p.EndUtc)
            .ToListAsync(ct);

        var desksFull = MembershipService.PeakUse(
            await MembershipService.DeskUseAsync(db, clock, query.Date, [], ct), query.Date, query.Date) >= MembershipService.Desks;
        int Minute(DateTime utc) => utc <= dayStart ? 0 : utc >= dayEnd ? 1440 : clock.LocalMinute(utc);

        var results = new List<ResourceAvailability>();
        foreach (var resource in list)
        {
            var taken = busy.Where(b => b.ResourceId == resource.Id).Select(b => (Minute(b.StartUtc), Minute(b.EndUtc)))
                .Concat(periods.Where(p => p.ResourceId == null || p.ResourceId == resource.Id).Select(p => (Minute(p.StartUtc), Minute(p.EndUtc))))
                .ToList();
            var segments = hours.IsOpen ? Segments(hours.OpensMinute, hours.ClosesMinute, taken) : [];

            // A desk is asked for by the day, so the chosen times do not apply to it.
            var desk = resource.Type == ResourceType.Workstation;
            var (from, until) = desk && hours.IsOpen ? (hours.OpensMinute, hours.ClosesMinute) : (query.StartMinute, query.EndMinute);
            var askedStart = clock.ToUtc(query.Date, from, GapHandling.ShiftForward);
            var askedEnd = clock.ToUtc(query.Date, until, GapHandling.ShiftForward);

            Availability status;
            string? reason = null;
            if (!hours.IsOpen || from < hours.OpensMinute || until > hours.ClosesMinute)
            {
                status = Availability.Closed;
            }
            else if (periods.FirstOrDefault(p => (p.ResourceId == null || p.ResourceId == resource.Id)
                && p.StartUtc < askedEnd && askedStart < p.EndUtc) is { } period)
            {
                status = Availability.Unavailable;
                reason = period.Reason;
            }
            else if (busy.Any(b => b.ResourceId == resource.Id && b.StartUtc < askedEnd && askedStart < b.EndUtc))
            {
                status = Availability.Busy;
            }
            else if (desk && desksFull)
            {
                status = Availability.Busy;
            }
            else
            {
                status = Availability.Available;
            }

            // The next free slot of the same length on that day, for "free from 11:00".
            int? freeFrom = null;
            if (!desk && status is Availability.Busy or Availability.Unavailable)
            {
                var length = query.EndMinute - query.StartMinute;
                freeFrom = segments.Where(s => s.Free && s.EndMinute - Math.Max(s.StartMinute, query.StartMinute) >= length && s.EndMinute > query.StartMinute)
                    .Select(s => (int?)Math.Max(s.StartMinute, query.StartMinute))
                    .FirstOrDefault();
            }
            results.Add(new ResourceAvailability(resource, status, reason, freeFrom, segments));
        }

        return results
            .OrderBy(r => r.Status)
            .ThenBy(r => r.Resource.Capacity)
            .ThenBy(r => r.Resource.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Splits the opening hours into free and busy parts.</summary>
    internal static List<DaySegment> Segments(int opens, int closes, IEnumerable<(int Start, int End)> taken)
    {
        var result = new List<DaySegment>();
        var cursor = opens;
        foreach (var (start, end) in taken.Select(t => (Math.Max(t.Start, opens), Math.Min(t.End, closes)))
                     .Where(t => t.Item1 < t.Item2).OrderBy(t => t.Item1))
        {
            if (start > cursor)
            {
                result.Add(new DaySegment(cursor, start, true));
            }
            if (end > cursor)
            {
                var from = Math.Max(start, cursor);
                if (result.Count > 0 && !result[^1].Free && result[^1].EndMinute >= from)
                {
                    result[^1] = result[^1] with { EndMinute = end };
                }
                else
                {
                    result.Add(new DaySegment(from, end, false));
                }
                cursor = end;
            }
        }
        if (cursor < closes)
        {
            result.Add(new DaySegment(cursor, closes, true));
        }
        return result;
    }

    internal static CalendarEntry View(Actor actor, Settings settings, Booking booking)
    {
        var own = booking.OrganizerId == actor.UserId;
        var full = own || actor.IsAdmin;
        return new CalendarEntry(
            EntryKind.Booking,
            booking.Id,
            booking.ResourceId,
            booking.StartUtc,
            booking.EndUtc,
            full || !booking.IsPrivate ? booking.Title : null,
            full || settings.ShowOrganizerNames ? booking.Organizer.Name : null,
            own,
            full,
            booking.SeriesId);
    }
}
