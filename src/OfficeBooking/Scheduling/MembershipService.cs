using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OfficeBooking.Data;
using OfficeBooking.Domain;

namespace OfficeBooking.Scheduling;

/// <summary>Why a membership cannot be made or ended. Each value has a translation "membership.problem.{name}".</summary>
public enum MembershipProblem
{
    NotFound,
    Forbidden,
    ResourceInactive,
    InvalidTerm,
    InPast,
    TooFarAhead,
    Taken,
    InvalidMember,
    Ended,
    Closed,
    DesksFull,
    OfficesFull,
}

/// <summary>Tells a member about a new or ended membership.</summary>
public interface IMembershipNotifier
{
    void Enqueue(BookingChange change, int membershipId);
}

public sealed class MembershipException(MembershipProblem problem) : Exception($"Membership rejected: {problem}")
{
    public MembershipProblem Problem { get; } = problem;
}

/// <summary>
/// Creates and ends memberships. Members can start their own; only administrators can end one early, act for
/// somebody else or record a start date in the past. The database itself refuses two memberships of an office on
/// the same day.
/// </summary>
public sealed class MembershipService(
    IDbContextFactory<BookingDbContext> dbFactory, SettingsService settings, BookingEvents events, IMembershipNotifier notifier)
{
    public const int MaxMonths = 12;

    private static readonly ResourceType[] OfficeTypes = [ResourceType.Office];

    private static readonly int[] OfficeTerms = [1, 3, 6, 12];
    private static readonly int[] MonthlyTerms = [.. Enumerable.Range(1, MaxMonths)];

    /// <summary>The lengths in months that can be chosen. Passes have their own length instead.</summary>
    public static IReadOnlyList<int> Terms(ResourceType type) => type == ResourceType.Office ? OfficeTerms : MonthlyTerms;

    /// <summary>
    /// Desks at Work Commons. Hot and dedicated desks are the same physical desks, so every pass and plan holds one
    /// of them on each day that it is valid.
    /// </summary>
    public const int Desks = 4;

    /// <summary>Private offices at Work Commons, however many office resources have been set up.</summary>
    public const int Offices = 2;

    /// <summary>The most desks or offices held on any one day from <paramref name="start"/> to <paramref name="end"/>.</summary>
    public static int PeakUse(IReadOnlyCollection<(DateOnly Start, DateOnly End)> held, DateOnly start, DateOnly end) =>
        // Use only rises on a day when a membership starts, so those days and the first one are enough.
        held.Select(h => h.Start).Where(day => day > start && day <= end).Append(start)
            .Max(day => held.Count(h => h.Start <= day && day <= h.End));

    /// <summary>Name of the database constraint (PostgreSQL) or trigger error (SQLite).</summary>
    public const string OverlapConstraint = "membership_overlap";

    public static DateOnly EndDate(ResourceType type, DateOnly start, int months) =>
        type.PassDays() is { } days ? start.AddDays(days - 1) : start.AddMonths(months).AddDays(-1);

    public async Task<Membership> CreateAsync(
        Actor actor, int resourceId, DateOnly start, int months, int? memberId = null, CancellationToken ct = default)
    {
        var member = memberId ?? actor.UserId;
        if (member != actor.UserId && !actor.IsAdmin)
        {
            throw new MembershipException(MembershipProblem.Forbidden);
        }

        var snapshot = settings.Current;
        var today = snapshot.Clock.Today;
        if (start > today.AddDays(snapshot.Settings.MaxDaysAhead))
        {
            throw new MembershipException(MembershipProblem.TooFarAhead);
        }
        // Checked before EndDate so that no date arithmetic can overflow.
        if (start < today.AddYears(-1))
        {
            throw new MembershipException(MembershipProblem.InPast);
        }
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var resource = await db.Resources.FindAsync([resourceId], ct);
        if (resource is null || !resource.Type.IsMembership())
        {
            throw new MembershipException(MembershipProblem.NotFound);
        }
        if (!resource.IsActive)
        {
            throw new MembershipException(MembershipProblem.ResourceInactive);
        }
        // A pass has its own length and is stored with no months.
        var passDays = resource.Type.PassDays();
        if (passDays is not null)
        {
            months = 0;
        }
        else if (!Terms(resource.Type).Contains(months))
        {
            throw new MembershipException(MembershipProblem.InvalidTerm);
        }
        var end = EndDate(resource.Type, start, months);
        // An administrator may record a membership that is already running.
        if (actor.IsAdmin ? end < today : start < today)
        {
            throw new MembershipException(MembershipProblem.InPast);
        }
        if (resource.Type == ResourceType.DayPass && !snapshot.HoursOn(start).IsOpen)
        {
            throw new MembershipException(MembershipProblem.Closed);
        }
        if (!await db.Users.AnyAsync(u => u.Id == member && u.IsActive, ct))
        {
            throw new MembershipException(MembershipProblem.InvalidMember);
        }

        var exclusive = resource.Type == ResourceType.Office;
        if (exclusive && await db.Memberships.AnyAsync(m => m.ResourceId == resourceId && m.Status == MembershipStatus.Active
            && m.StartDate <= end && start <= m.EndDate, ct))
        {
            throw new MembershipException(MembershipProblem.Taken);
        }

        // Counting and saving happen in one transaction, so that two people cannot both get the last desk. SQLite
        // lets only one such transaction write at a time; PostgreSQL needs the lock.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (resource.Type.UsesDesk() || resource.Type == ResourceType.Office)
        {
            if (db.Database.IsNpgsql())
            {
                await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtext('space_pool'))", ct);
            }
            var from = start < today ? today : start;
            var (types, limit, full) = resource.Type.UsesDesk()
                ? (ResourceTypeExtensions.DeskTypes, Desks, MembershipProblem.DesksFull)
                : (OfficeTypes, Offices, MembershipProblem.OfficesFull);
            var held = resource.Type.UsesDesk()
                ? await DeskUseAsync(db, settings.Clock, from, [], ct)
                : await HoldsAsync(db, types, from, ct);
            if (PeakUse(held, from, end) >= limit)
            {
                throw new MembershipException(full);
            }
        }

        var membership = new Membership
        {
            ResourceId = resourceId,
            MemberId = member,
            StartDate = start,
            EndDate = end,
            Months = months,
            IsExclusive = exclusive,
            CreatedUtc = snapshot.Clock.UtcNow,
        };
        db.Memberships.Add(membership);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception ex) when (IsOverlapViolation(ex))
        {
            throw new MembershipException(MembershipProblem.Taken);
        }
        events.Publish([resourceId]);
        notifier.Enqueue(BookingChange.Created, membership.Id);
        return membership;
    }

    /// <summary>
    /// Ends a membership early (administrators only). One that has not started is cancelled; a running one ends
    /// today, and an office is free again from tomorrow.
    /// </summary>
    public async Task EndAsync(Actor actor, int id, CancellationToken ct = default)
    {
        if (!actor.IsAdmin)
        {
            throw new MembershipException(MembershipProblem.Forbidden);
        }
        var clock = settings.Clock;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var membership = await db.Memberships.SingleOrDefaultAsync(m => m.Id == id, ct)
            ?? throw new MembershipException(MembershipProblem.NotFound);
        if (membership.Status != MembershipStatus.Active || membership.CancelledUtc is not null || membership.EndDate < clock.Today)
        {
            throw new MembershipException(MembershipProblem.Ended);
        }
        if (membership.StartDate > clock.Today)
        {
            membership.Status = MembershipStatus.Cancelled;
        }
        else
        {
            membership.EndDate = clock.Today;
        }
        membership.CancelledUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        events.Publish([membership.ResourceId]);
        // A cancelled membership never started; a running one is only shortened.
        notifier.Enqueue(membership.Status == MembershipStatus.Cancelled ? BookingChange.Cancelled : BookingChange.Updated, membership.Id);
    }

    /// <summary>Current and coming memberships: everyone's for an administrator, otherwise the user's own.</summary>
    public async Task<List<Membership>> ListAsync(Actor actor, CancellationToken ct = default)
    {
        var today = settings.Clock.Today;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Memberships.AsNoTracking().Include(m => m.Resource).Include(m => m.Member)
            .Where(m => m.Status == MembershipStatus.Active && m.EndDate >= today)
            .Where(m => actor.IsAdmin || m.MemberId == actor.UserId)
            .OrderBy(m => m.EndDate).ThenBy(m => m.Id)
            .ToListAsync(ct);
    }

    /// <summary>The last taken day of each office that has a current or coming membership. No names.</summary>
    public async Task<Dictionary<int, DateOnly>> TakenUntilAsync(CancellationToken ct = default)
    {
        var today = settings.Clock.Today;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var taken = await db.Memberships.AsNoTracking()
            .Where(m => m.IsExclusive && m.Status == MembershipStatus.Active && m.EndDate >= today)
            .Select(m => new { m.ResourceId, m.EndDate })
            .ToListAsync(ct);
        return taken.GroupBy(m => m.ResourceId).ToDictionary(g => g.Key, g => g.Max(m => m.EndDate));
    }

    /// <summary>The dates on which desks are held, from today on. No names.</summary>
    public async Task<List<(DateOnly Start, DateOnly End)>> DeskHoldsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await DeskUseAsync(db, settings.Clock, settings.Clock.Today, [], ct);
    }

    /// <summary>The dates on which private offices are held, from today on. No names.</summary>
    public Task<List<(DateOnly Start, DateOnly End)>> OfficeHoldsAsync(CancellationToken ct = default) =>
        HoldsAsync(OfficeTypes, ct);

    private async Task<List<(DateOnly Start, DateOnly End)>> HoldsAsync(ResourceType[] types, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await HoldsAsync(db, types, settings.Clock.Today, ct);
    }

    private static async Task<List<(DateOnly Start, DateOnly End)>> HoldsAsync(
        BookingDbContext db, ResourceType[] types, DateOnly from, CancellationToken ct)
    {
        var held = await db.Memberships.AsNoTracking()
            .Where(m => m.Status == MembershipStatus.Active && m.EndDate >= from && types.Contains(m.Resource.Type))
            .Select(m => new { m.StartDate, m.EndDate })
            .ToListAsync(ct);
        return held.Select(h => (h.StartDate, h.EndDate)).ToList();
    }

    /// <summary>
    /// Every use of the shared desks from <paramref name="from"/> on: desk passes and plans, and desks booked for a
    /// day. A day booked by someone whose pass covers it is that pass's desk, and is not counted twice.
    /// </summary>
    internal static async Task<List<(DateOnly Start, DateOnly End)>> DeskUseAsync(
        BookingDbContext db, OfficeClock clock, DateOnly from, int[] ignoreBookings, CancellationToken ct)
    {
        var passes = await db.Memberships.AsNoTracking()
            .Where(m => m.Status == MembershipStatus.Active && m.EndDate >= from && ResourceTypeExtensions.DeskTypes.Contains(m.Resource.Type))
            .Select(m => new { m.MemberId, m.StartDate, m.EndDate })
            .ToListAsync(ct);
        var since = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);
        var days = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == BookingStatus.Active && b.EndUtc > since && b.Resource.Type == ResourceType.Workstation
                && !ignoreBookings.Contains(b.Id))
            .Select(b => new { b.OrganizerId, b.StartUtc })
            .ToListAsync(ct);
        var use = passes.Select(p => (Start: p.StartDate, End: p.EndDate)).ToList();
        use.AddRange(days
            .Select(b => (b.OrganizerId, Day: clock.LocalDate(b.StartUtc)))
            .Where(b => b.Day >= from && !passes.Any(p => p.MemberId == b.OrganizerId && p.StartDate <= b.Day && b.Day <= p.EndDate))
            .Select(b => (b.Day, b.Day)));
        return use;
    }

    private static bool IsOverlapViolation(Exception ex)
    {
        for (Exception? e = ex; e is not null; e = e.InnerException)
        {
            switch (e)
            {
                case PostgresException pg when pg.SqlState is PostgresErrorCodes.ExclusionViolation or PostgresErrorCodes.DeadlockDetected:
                case SqliteException sqlite when sqlite.Message.Contains(OverlapConstraint, StringComparison.Ordinal):
                    return true;
            }
        }
        return false;
    }
}
