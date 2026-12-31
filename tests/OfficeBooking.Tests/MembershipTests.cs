using Microsoft.EntityFrameworkCore;
using OfficeBooking.Domain;
using OfficeBooking.Scheduling;
using static OfficeBooking.Tests.TestApp;

namespace OfficeBooking.Tests;

public sealed class MembershipTests : IAsyncLifetime
{
    private TestApp app = null!;
    private readonly Sent sent = new();
    private MembershipService members = null!;
    private User emma = null!;
    private User oliver = null!;
    private User admin = null!;
    private Resource office = null!;
    private Resource mail = null!;

    public async ValueTask InitializeAsync()
    {
        app = await CreateAsync();
        members = new MembershipService(app.Db, app.Settings, new BookingEvents(), sent);
        emma = await app.UserAsync("Emma");
        oliver = await app.UserAsync("Oliver");
        admin = await app.UserAsync("Ada", UserRole.Admin);
        office = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Office 1", Type = ResourceType.Office });
        mail = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Mail", Type = ResourceType.VirtualMail });
    }

    public ValueTask DisposeAsync() => app.DisposeAsync();

    private sealed class Sent : IMembershipNotifier
    {
        public List<BookingChange> Changes { get; } = [];

        public void Enqueue(BookingChange change, int membershipId) => Changes.Add(change);
    }

    [Fact]
    public async Task Tells_the_member_about_a_new_and_an_ended_membership()
    {
        var membership = await members.CreateAsync(As(emma), office.Id, Monday, 12);
        await members.EndAsync(As(admin), membership.Id);

        Assert.Equal([BookingChange.Created, BookingChange.Updated], sent.Changes);
    }

    private static async Task<MembershipProblem> ProblemAsync(Func<Task> action) =>
        (await Assert.ThrowsAsync<MembershipException>(action)).Problem;

    [Theory]
    [InlineData(ResourceType.DayPass, 1)]
    [InlineData(ResourceType.WeekPass, 7)]
    public async Task A_pass_has_its_own_length(ResourceType type, int days)
    {
        var pass = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Pass", Type = type });

        var membership = await members.CreateAsync(As(emma), pass.Id, Monday, 12);

        Assert.Equal(Monday.AddDays(days - 1), membership.EndDate);
        Assert.Equal(0, membership.Months);
    }

    [Fact]
    public async Task Desk_passes_and_plans_share_four_desks()
    {
        var dedicated = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Dedicated", Type = ResourceType.DeskPlan });
        var day = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Day", Type = ResourceType.DayPass });
        for (var i = 0; i < MembershipService.Desks; i++)
        {
            await members.CreateAsync(As(emma), dedicated.Id, Monday, 1);
        }

        Assert.Equal(MembershipProblem.DesksFull, await ProblemAsync(() => members.CreateAsync(As(oliver), day.Id, Monday, 0)));
        await members.CreateAsync(As(oliver), mail.Id, Monday, 1);
        await members.CreateAsync(As(oliver), day.Id, Monday.AddMonths(1), 0);
    }

    [Fact]
    public async Task Passes_on_different_days_do_not_add_up()
    {
        var dedicated = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Dedicated", Type = ResourceType.DeskPlan });
        var day = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Day", Type = ResourceType.DayPass });
        for (var i = 0; i < MembershipService.Desks; i++)
        {
            await members.CreateAsync(As(emma), day.Id, Monday.AddDays(i), 0);
        }

        await members.CreateAsync(As(oliver), dedicated.Id, Monday, 1);
    }

    [Fact]
    public async Task Two_people_cannot_both_get_the_last_desk()
    {
        var plan = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Plan", Type = ResourceType.DeskPlan });

        var attempts = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
        {
            try
            {
                await members.CreateAsync(As(emma), plan.Id, Monday, 1);
                return true;
            }
            catch (MembershipException e) when (e.Problem == MembershipProblem.DesksFull)
            {
                return false;
            }
        })));

        Assert.Equal(MembershipService.Desks, attempts.Count(made => made));
    }

    [Fact]
    public async Task No_more_than_two_private_offices_are_taken()
    {
        var second = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Office 2", Type = ResourceType.Office });
        var third = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Office 3", Type = ResourceType.Office });
        await members.CreateAsync(As(emma), office.Id, Monday, 1);
        await members.CreateAsync(As(emma), second.Id, Monday, 1);

        Assert.Equal(MembershipProblem.OfficesFull, await ProblemAsync(() => members.CreateAsync(As(oliver), third.Id, Monday, 1)));
        await members.CreateAsync(As(oliver), third.Id, Monday.AddMonths(1), 1);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(6, true)]
    [InlineData(9, false)]
    [InlineData(11, false)]
    [InlineData(12, true)]
    public async Task A_private_office_is_taken_for_1_3_6_or_12_months(int months, bool allowed)
    {
        if (allowed)
        {
            Assert.Equal(months, (await members.CreateAsync(As(emma), office.Id, Monday, months)).Months);
        }
        else
        {
            Assert.Equal(MembershipProblem.InvalidTerm,
                await ProblemAsync(() => members.CreateAsync(As(emma), office.Id, Monday, months)));
        }
    }

    [Fact]
    public async Task The_standard_plans_are_added_once_and_only_by_an_administrator()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => app.Admin.AddStandardPlansAsync(As(emma)));
        await app.Admin.AddStandardPlansAsync(As(admin));
        await app.Admin.AddStandardPlansAsync(As(admin));

        await using var db = await app.Db.CreateDbContextAsync();
        Assert.Equal(1, await db.Resources.CountAsync(r => r.Type == ResourceType.DayPass));
        Assert.Equal(3, await db.Resources.CountAsync(r => r.Type == ResourceType.DeskPlan));
    }

    [Fact]
    public async Task A_year_ends_the_day_before_the_anniversary()
    {
        var membership = await members.CreateAsync(As(emma), office.Id, Monday, 12);

        Assert.Equal(Monday.AddYears(1).AddDays(-1), membership.EndDate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public async Task Rejects_a_term_outside_one_to_twelve_months(int months) =>
        Assert.Equal(MembershipProblem.InvalidTerm, await ProblemAsync(() => members.CreateAsync(As(emma), office.Id, Monday, months)));

    [Fact]
    public async Task An_office_has_one_member_at_a_time()
    {
        var first = await members.CreateAsync(As(emma), office.Id, Monday, 1);

        Assert.Equal(MembershipProblem.Taken, await ProblemAsync(() => members.CreateAsync(As(oliver), office.Id, first.EndDate, 1)));
        await members.CreateAsync(As(oliver), office.Id, first.EndDate.AddDays(1), 1);
    }

    [Fact]
    public async Task Virtual_mail_has_no_limit()
    {
        await members.CreateAsync(As(emma), mail.Id, Monday, 12);
        await members.CreateAsync(As(oliver), mail.Id, Monday, 12);

        Assert.Equal(2, (await members.ListAsync(As(admin))).Count);
        Assert.Single(await members.ListAsync(As(emma)));
    }

    [Fact]
    public async Task Only_an_administrator_ends_a_membership()
    {
        var membership = await members.CreateAsync(As(emma), office.Id, Monday, 12);

        Assert.Equal(MembershipProblem.Forbidden, await ProblemAsync(() => members.EndAsync(As(emma), membership.Id)));
        await members.EndAsync(As(admin), membership.Id);
        Assert.Equal(MembershipProblem.Ended, await ProblemAsync(() => members.EndAsync(As(admin), membership.Id)));
        await members.CreateAsync(As(oliver), office.Id, Monday.AddDays(1), 1);
    }

    [Fact]
    public async Task An_office_cannot_be_booked_by_the_hour()
    {
        var ex = await Assert.ThrowsAsync<BookingException>(
            () => app.Bookings.CreateAsync(As(emma), Request(office, Monday, "09:00", "10:00")));

        Assert.Equal(BookingProblem.MembershipOnly, ex.Problem);
    }

    [Fact]
    public async Task The_database_itself_refuses_a_second_member_of_an_office()
    {
        var first = await members.CreateAsync(As(emma), office.Id, Monday, 1);
        await using var db = await app.Db.CreateDbContextAsync();
        db.Memberships.Add(new Membership
        {
            ResourceId = office.Id,
            MemberId = oliver.Id,
            StartDate = first.EndDate,
            EndDate = first.EndDate.AddDays(5),
            Months = 1,
            IsExclusive = true,
        });

        await Assert.ThrowsAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Deleting_a_resource_removes_its_bookings_and_memberships()
    {
        var room = await app.ResourceAsync("Birch");
        await app.Bookings.CreateAsync(As(emma), Request(room, Monday.AddDays(1), "09:00", "10:00"));
        await members.CreateAsync(As(emma), office.Id, Monday, 12);

        await app.Admin.DeleteResourceAsync(room.Id);
        await app.Admin.DeleteResourceAsync(office.Id);

        Assert.Empty(await members.ListAsync(As(admin)));
        Assert.Empty(await app.Calendar.MyBookingsAsync(As(emma), upcoming: true));
    }
}
