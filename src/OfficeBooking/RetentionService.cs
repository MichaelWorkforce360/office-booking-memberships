using Microsoft.EntityFrameworkCore;
using OfficeBooking.Data;
using OfficeBooking.Domain;
using OfficeBooking.Scheduling;

namespace OfficeBooking;

/// <summary>
/// Once a day, deletes bookings that ended (or were cancelled) longer ago than the retention period in the
/// settings, and unavailable periods that have ended, so that old reservation data is not kept forever.
/// </summary>
public sealed class RetentionService(IDbContextFactory<BookingDbContext> dbFactory, SettingsService settings, ILogger<RetentionService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            try
            {
                var deleted = await PurgeAsync(stoppingToken);
                if (deleted > 0)
                {
                    Log.RetentionDeleted(logger, deleted);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.RetentionFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task<int> PurgeAsync(CancellationToken ct = default)
    {
        var snapshot = settings.Current;
        var cutoff = snapshot.Clock.UtcNow.AddDays(-snapshot.Settings.RetentionDays);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var deleted = await db.Bookings.Where(b => b.EndUtc < cutoff || (b.CancelledUtc != null && b.CancelledUtc < cutoff)).ExecuteDeleteAsync(ct);
        await db.UnavailablePeriods.Where(p => p.EndUtc < cutoff).ExecuteDeleteAsync(ct);
        var cutoffDate = DateOnly.FromDateTime(cutoff);
        await db.Memberships.Where(m => m.EndDate < cutoffDate || (m.CancelledUtc != null && m.Status == MembershipStatus.Cancelled && m.CancelledUtc < cutoff))
            .ExecuteDeleteAsync(ct);
        await db.BookingSeries.Where(s => !s.Bookings.Any()).ExecuteDeleteAsync(ct);
        return deleted;
    }
}
