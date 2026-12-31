using OfficeBooking.Domain;
using OfficeBooking.Scheduling;
using static OfficeBooking.Tests.TestApp;

namespace OfficeBooking.Tests;

public sealed class UserDetailTests : IAsyncLifetime
{
    private TestApp app = null!;

    public async ValueTask InitializeAsync() => app = await CreateAsync();

    public ValueTask DisposeAsync() => app.DisposeAsync();

    [Fact]
    public async Task Contact_details_are_kept_unless_changed()
    {
        var admin = await app.UserAsync("Ada", UserRole.Admin);
        var emma = await app.UserAsync("Emma");
        var form = new UserForm { Name = "Emma", Email = emma.Email, Phone = " 604 555 0100 ", Company = "Acme" };
        await app.Admin.SaveUserAsync(As(admin), emma.Id, form);

        var saved = await app.Admin.SaveUserAsync(As(admin), emma.Id, new UserForm { Name = "Emma", Email = emma.Email });

        Assert.Equal(("604 555 0100", "Acme"), (saved.Phone, saved.Company));
        await Assert.ThrowsAsync<AdminException>(() => app.Admin.SaveUserAsync(As(admin), emma.Id,
            new UserForm { Name = "Emma", Email = emma.Email, Phone = new string('1', 31) }));
    }

    [Fact]
    public async Task History_lists_only_that_persons_memberships()
    {
        var emma = await app.UserAsync("Emma");
        var oliver = await app.UserAsync("Oliver");
        var mail = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Mail", Type = ResourceType.VirtualMail });
        var members = new MembershipService(app.Db, app.Settings, new BookingEvents(), new Silent());
        await members.CreateAsync(As(emma), mail.Id, Monday, 1);
        await members.CreateAsync(As(oliver), mail.Id, Monday, 3);

        var (bookings, memberships) = await app.Admin.UserHistoryAsync(emma.Id);

        Assert.Empty(bookings);
        Assert.Equal(emma.Id, Assert.Single(memberships).MemberId);
    }

    private sealed class Silent : IMembershipNotifier
    {
        public void Enqueue(BookingChange change, int membershipId)
        {
        }
    }
}
