using Microsoft.EntityFrameworkCore;
using OfficeBooking.Data;
using OfficeBooking.Domain;

using OfficeBooking.Localization;

namespace OfficeBooking.Scheduling;

/// <summary>One resource in a month. <see cref="Unpriced"/> is set when something booked has no price to count.</summary>
public sealed record ReportLine(
    int ResourceId, string Name, ResourceType Type, int Bookings, decimal Hours, int Memberships, decimal Revenue, bool Unpriced);

/// <summary>A calendar month. <see cref="Month"/> is its first day.</summary>
public sealed record MonthReport(DateOnly Month, IReadOnlyList<ReportLine> Lines, int NewMemberships)
{
    public int Bookings => Lines.Sum(l => l.Bookings);

    public decimal Hours => Lines.Sum(l => l.Hours);

    public int Memberships => Lines.Sum(l => l.Memberships);

    public decimal Revenue => Lines.Sum(l => l.Revenue);
}

/// <summary>
/// Monthly totals for administrators. Revenue is the value of what was booked, not money received. A monthly
/// membership counts its price in each calendar month in which one of its membership months begins, a pass in the
/// month it starts, and an hourly booking by its length. Cancelled bookings and memberships do not count.
/// </summary>
public sealed class ReportService(IDbContextFactory<BookingDbContext> dbFactory, SettingsService settings)
{
    /// <summary>The <paramref name="count"/> months that end with <paramref name="last"/>, newest first.</summary>
    public async Task<List<MonthReport>> MonthsAsync(Actor actor, DateOnly last, int count = 1, CancellationToken ct = default)
    {
        if (!actor.IsAdmin)
        {
            throw new UnauthorizedAccessException();
        }
        last = new DateOnly(last.Year, last.Month, 1);
        var first = last.AddMonths(1 - count);
        var after = last.AddMonths(1);
        var clock = settings.Clock;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var resources = await db.Resources.AsNoTracking().ToDictionaryAsync(r => r.Id, ct);
        // A day of margin on both sides covers every time zone; the local date decides below.
        var from = first.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-2);
        var to = after.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(2);
        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == BookingStatus.Active && b.StartUtc >= from && b.StartUtc < to)
            .ToListAsync(ct);
        var memberships = await db.Memberships.AsNoTracking()
            .Where(m => m.Status == MembershipStatus.Active && m.StartDate < after && m.EndDate >= first)
            .ToListAsync(ct);

        var reports = new List<MonthReport>(count);
        for (var month = last; month >= first; month = month.AddMonths(-1))
        {
            var next = month.AddMonths(1);
            var booked = bookings.Where(b => clock.LocalDate(b.StartUtc) is var day && day >= month && day < next)
                .ToLookup(b => b.ResourceId);
            var held = memberships.Where(m => m.StartDate < next && m.EndDate >= month).ToLookup(m => m.ResourceId);
            var lines = booked.Select(g => g.Key).Union(held.Select(g => g.Key))
                .Select(id => Line(resources[id], booked[id].ToList(), held[id].ToList(), month, next))
                .OrderByDescending(l => l.Revenue).ThenBy(l => l.Name, StringComparer.CurrentCulture)
                .ToList();
            var started = memberships.Count(m => m.StartDate >= month && m.StartDate < next);
            reports.Add(new MonthReport(month, lines, started));
        }
        return reports;
    }

    private static ReportLine Line(
        Resource resource, List<Booking> bookings, List<Membership> memberships, DateOnly month, DateOnly next)
    {
        var revenue = 0m;
        var unpriced = false;
        // What was booked before the resource had a price is counted at its price now.
        // Bookings of anything else by the hour are counted, but are not charged for.
        foreach (var booking in resource.Type.HasPrice() ? bookings : [])
        {
            var rate = booking.Rate ?? resource.Price;
            unpriced |= rate is null;
            revenue += Math.Round((rate ?? 0) * (decimal)booking.Duration.TotalHours, 2);
        }
        foreach (var membership in memberships)
        {
            var price = membership.Price ?? resource.Price;
            unpriced |= price is null;
            revenue += (price ?? 0) * Charges(membership, month, next);
        }
        return new ReportLine(
            resource.Id, resource.DisplayName(), resource.Type, bookings.Count,
            (decimal)bookings.Sum(b => b.Duration.TotalHours), memberships.Count, revenue, unpriced);
    }

    /// <summary>How many times a membership is charged in the month from <paramref name="month"/>.</summary>
    private static int Charges(Membership membership, DateOnly month, DateOnly next)
    {
        var starts = membership.Months == 0
            ? [membership.StartDate]
            : Enumerable.Range(0, membership.Months).Select(i => membership.StartDate.AddMonths(i));
        // A membership ended early is not charged for months that would have begun after its last day.
        return starts.Count(day => day >= month && day < next && day <= membership.EndDate);
    }
}
