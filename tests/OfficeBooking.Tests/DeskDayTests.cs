using OfficeBooking.Domain;
using OfficeBooking.Scheduling;
using static OfficeBooking.Tests.TestApp;

namespace OfficeBooking.Tests;

public sealed class DeskDayTests : IAsyncLifetime
{
    private TestApp app = null!;
    private MembershipService members = null!;
    private readonly List<Resource> desks = [];
    private readonly List<User> people = [];

    public async ValueTask InitializeAsync()
    {
        app = await CreateAsync();
        members = new MembershipService(app.Db, app.Settings, new BookingEvents(), new Silent());
        foreach (var i in Enumerable.Range(1, 5))
        {
            desks.Add(await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = $"Desk {i}", Type = ResourceType.Workstation }));
            people.Add(await app.UserAsync($"Person{i}"));
        }
    }

    public ValueTask DisposeAsync() => app.DisposeAsync();

    private Task<Booking> BookAsync(int person, int desk) =>
        app.Bookings.CreateAsync(As(people[person]), Request(desks[desk], Monday, "10:00", "10:15", "Desk"));

    [Fact]
    public async Task A_desk_is_booked_for_the_whole_day_whatever_time_is_asked()
    {
        var booking = await BookAsync(0, 0);

        var hours = app.Settings.Current.HoursOn(Monday);
        Assert.Equal(hours.ClosesMinute - hours.OpensMinute, (int)booking.Duration.TotalMinutes);
        var again = await Assert.ThrowsAsync<BookingException>(() => BookAsync(1, 0));
        Assert.Equal(BookingProblem.Overlap, again.Problem);
    }

    [Fact]
    public async Task Passes_and_booked_desks_share_the_four_desks()
    {
        var pass = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Day", Type = ResourceType.DayPass });
        await members.CreateAsync(As(people[0]), pass.Id, Monday, 1);
        await members.CreateAsync(As(people[1]), pass.Id, Monday, 1);
        // Someone with a pass who picks a desk uses the desk of the pass.
        await BookAsync(0, 0);
        await BookAsync(2, 1);
        await BookAsync(3, 2);

        var full = await Assert.ThrowsAsync<BookingException>(() => BookAsync(4, 3));
        Assert.Equal(BookingProblem.DesksFull, full.Problem);
        var noPass = await Assert.ThrowsAsync<MembershipException>(() => members.CreateAsync(As(people[4]), pass.Id, Monday, 1));
        Assert.Equal(MembershipProblem.DesksFull, noPass.Problem);
    }

    private sealed class Silent : IMembershipNotifier
    {
        public void Enqueue(BookingChange change, int membershipId)
        {
        }
    }
}
