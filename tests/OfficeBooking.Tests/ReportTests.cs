using OfficeBooking.Domain;
using OfficeBooking.Scheduling;
using static OfficeBooking.Tests.TestApp;

namespace OfficeBooking.Tests;

public sealed class ReportTests : IAsyncLifetime
{
    private TestApp app = null!;
    private MembershipService members = null!;
    private ReportService reports = null!;
    private User emma = null!;
    private User admin = null!;

    public async ValueTask InitializeAsync()
    {
        app = await CreateAsync();
        members = new MembershipService(app.Db, app.Settings, new BookingEvents(), new Silent());
        reports = new ReportService(app.Db, app.Settings);
        emma = await app.UserAsync("Emma");
        admin = await app.UserAsync("Ada", UserRole.Admin);
    }

    public ValueTask DisposeAsync() => app.DisposeAsync();

    private Task<Resource> AddAsync(string name, ResourceType type, decimal? price) =>
        app.Admin.SaveResourceAsync(null, new ResourceForm { Name = name, Type = type, Price = price });

    private static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);

    [Fact]
    public async Task A_membership_counts_its_price_in_each_month_of_its_term()
    {
        var office = await AddAsync("Office", ResourceType.Office, 800);
        await members.CreateAsync(As(emma), office.Id, Monday, 3);
        // A later price change does not touch what was already taken.
        await app.Admin.SaveResourceAsync(office.Id, new ResourceForm { Name = "Office", Type = ResourceType.Office, Price = 900 });

        var months = await reports.MonthsAsync(As(admin), MonthOf(Monday).AddMonths(3), 4);

        Assert.Equal([0m, 800, 800, 800], months.Select(m => m.Revenue));
        Assert.Equal(1, months[^1].NewMemberships);
    }

    [Fact]
    public async Task A_room_booking_counts_its_length_at_the_price_of_the_day()
    {
        var room = await AddAsync("Room", ResourceType.MeetingRoom, 30);
        await app.Bookings.CreateAsync(As(emma), Request(room, Monday.AddDays(1), "09:00", "10:30"));
        await app.Admin.SaveResourceAsync(room.Id, new ResourceForm { Name = "Room", Type = ResourceType.MeetingRoom, Price = 40 });

        var month = (await reports.MonthsAsync(As(admin), Monday.AddDays(1)))[0];

        Assert.Equal((1, 1.5m, 45m), (month.Bookings, month.Hours, month.Revenue));
    }

    [Fact]
    public async Task Only_meeting_rooms_are_charged_by_the_hour()
    {
        var van = await AddAsync("Van", ResourceType.SharedResource, 30);
        await app.Bookings.CreateAsync(As(emma), Request(van, Monday.AddDays(1), "09:00", "10:00"));

        var line = Assert.Single((await reports.MonthsAsync(As(admin), Monday))[0].Lines);

        Assert.Equal((1, 0m, false), (line.Bookings, line.Revenue, line.Unpriced));
    }

    [Fact]
    public async Task A_cancelled_membership_counts_nothing()
    {
        var mail = await AddAsync("Mail", ResourceType.VirtualMail, 50);
        var membership = await members.CreateAsync(As(emma), mail.Id, Monday.AddMonths(1), 2);
        await members.EndAsync(As(admin), membership.Id);

        var month = (await reports.MonthsAsync(As(admin), MonthOf(Monday).AddMonths(1)))[0];

        Assert.Empty(month.Lines);
    }

    [Fact]
    public async Task A_resource_without_a_price_is_pointed_out()
    {
        var mail = await AddAsync("Mail", ResourceType.VirtualMail, null);
        await members.CreateAsync(As(emma), mail.Id, Monday, 1);

        var line = Assert.Single((await reports.MonthsAsync(As(admin), Monday))[0].Lines);

        Assert.True(line.Unpriced);
        Assert.Equal(0, line.Revenue);
    }

    [Fact]
    public async Task Only_administrators_get_reports() =>
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => reports.MonthsAsync(As(emma), Monday));

    private sealed class Silent : IMembershipNotifier
    {
        public void Enqueue(BookingChange change, int membershipId)
        {
        }
    }
}
