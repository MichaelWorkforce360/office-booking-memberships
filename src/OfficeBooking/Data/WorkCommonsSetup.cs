using Microsoft.EntityFrameworkCore;
using OfficeBooking.Domain;

namespace OfficeBooking.Data;

/// <summary>
/// Setup for Work Commons, run with <c>--work-commons-setup</c>: adds the virtual office and desk plans published on
/// www.workcommons.ca and the two private offices, and removes two of the sample meeting rooms, with their sample bookings.
/// Plans that exist already are left as they are.
/// </summary>
public static class WorkCommonsSetup
{
    private static readonly (ResourceType Type, string Name, int Price, string Description)[] Plans =
    [
        (ResourceType.VirtualMail, "Basic Virtual Office – $50/month", 50,
            "Professional business address · Mail receiving and notification · 2 packages received per month · "
            + "3 hours free visitor parking"),
        (ResourceType.VirtualMail, "Virtual Office Plus – $75/month", 75,
            "Everything in Basic · 1 hot desk day pass per month · 3 additional packages received per month · "
            + "Basic admin tasks (for example copying)"),
        (ResourceType.DayPass, "Hotdesk Day Pass – $25/day", 25,
            "1 access day · No meeting room hours · No mail or package receiving · No private storage · No 24/7 access"),
        (ResourceType.WeekPass, "5 Day Hotdesk Pass – $90/week", 90,
            "5 access days · No meeting room hours · No mail or package receiving · No private storage · No 24/7 access"),
        (ResourceType.DeskPlan, "10 Day Hotdesk Pass – $150/month", 150,
            "10 access days · No meeting room hours · No mail or package receiving · No private storage · No 24/7 access"),
        (ResourceType.DeskPlan, "Monthly Hotdesk – $250/month", 250,
            "Unlimited access (30 days) · 2 meeting room hours a month · Mail and package receiving · No 24/7 access"),
        (ResourceType.DeskPlan, "24/7 Dedicated Desk – $350/month", 350,
            "Your own reserved desk · 24/7 access · 4 meeting room hours a month · Mail and package receiving · "
            + "Private storage"),
    ];

    private static readonly string[] SurplusSampleRooms =
        ["Meeting room Pine", "Neuvotteluhuone Mänty", "Quiet room", "Hiljainen huone", "松树会议室", "静音室"];


    /// <summary>Adds the plans and offices that are missing. Removes nothing; the caller saves.</summary>
    public static async Task AddPlansAsync(BookingDbContext db, CancellationToken ct = default)
    {
        foreach (var (type, name, price, description) in Plans)
        {
            var existing = await db.Resources.SingleOrDefaultAsync(r => r.Name == name, ct);
            if (existing is null)
            {
                var plan = new Resource
                {
                    Name = name,
                    Type = type,
                    Capacity = 1,
                    Price = price,
                    Description = description,
                };
                StandardChinese.Fill(plan);
                db.Resources.Add(plan);
            }
            else
            {
                // A plan added before prices were stored. A price set by the administrator stays.
                existing.Price ??= price;
            }
        }

        // The two private offices, unless offices have been set up already. Their price is for the administrator to add.
        if (!await db.Resources.AnyAsync(r => r.Type == ResourceType.Office, ct))
        {
            foreach (var i in Enumerable.Range(1, 2))
            {
                var office = new Resource { Name = $"Private Office {i}", Type = ResourceType.Office, Capacity = 1 };
                StandardChinese.Fill(office);
                db.Resources.Add(office);
            }
        }
    }

    public static async Task RunAsync(BookingDbContext db, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await AddPlansAsync(db, ct);

        // Two sample meeting rooms stay, and the desks, which can be booked for a day.
        var surplus = await db.Resources
            .Where(r => r.Type == ResourceType.MeetingRoom && SurplusSampleRooms.Contains(r.Name))
            .ToListAsync(ct);
        var ids = surplus.Select(r => r.Id).ToList();
        await db.Bookings.Where(b => ids.Contains(b.ResourceId)).ExecuteDeleteAsync(ct);
        await db.BookingSeries.Where(s => !s.Bookings.Any()).ExecuteDeleteAsync(ct);
        db.Resources.RemoveRange(surplus);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
