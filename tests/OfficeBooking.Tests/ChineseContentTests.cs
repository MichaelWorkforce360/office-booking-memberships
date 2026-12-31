using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MimeKit;
using OfficeBooking.Data;
using OfficeBooking.Domain;
using OfficeBooking.Email;
using OfficeBooking.Localization;
using OfficeBooking.Scheduling;
using static OfficeBooking.Tests.TestApp;

namespace OfficeBooking.Tests;

public sealed class ChineseContentTests : IAsyncLifetime
{
    private TestApp app = null!;

    public async ValueTask InitializeAsync() => app = await CreateAsync();

    public ValueTask DisposeAsync() => app.DisposeAsync();

    [Fact]
    public void Chinese_is_shown_to_Chinese_users_only_and_a_blank_one_falls_back()
    {
        var desk = new Resource { Name = "Desk A1", Location = "1st floor", NameZh = "工位 A1", LocationZh = " " };

        Assert.Equal("工位 A1", desk.NameIn("zh"));
        Assert.Equal("Desk A1", desk.NameIn("en"));
        Assert.Equal("1st floor", desk.LocationIn("zh"));
    }

    [Fact]
    public void Sample_desks_keep_their_letter()
    {
        var desk = new Resource { Name = "Hot Desk A2" };

        StandardChinese.Fill(desk);

        Assert.Equal("流动工位 A2", desk.NameZh);
    }

    [Fact]
    public async Task A_Chinese_confirmation_uses_the_Chinese_room_name()
    {
        var room = await app.ResourceAsync("Spruce");
        await using (var db = await app.Db.CreateDbContextAsync())
        {
            await db.Resources.Where(r => r.Id == room.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.NameZh, "云杉会议室"));
        }

        var emma = await app.UserAsync("Emma");
        await app.Accounts.SetLanguageAsync(emma.Id, "zh");
        var booking = await app.Bookings.CreateAsync(As(emma), Request(room, Monday, "10:00", "11:00", "Planning"));
        var options = Options.Create(new EmailOptions { Host = "localhost", From = "office@example.com" });
        var notifier = new EmailNotifier(options, app.Db, app.Settings, new Unused(), NullLogger<EmailNotifier>.Instance);

        var message = await notifier.BuildAsync(BookingChange.Created, [booking.Id], default);

        Assert.Contains("云杉会议室", message!.Subject, StringComparison.Ordinal);
        Assert.Contains("云杉会议室", message.TextBody, StringComparison.Ordinal);
    }

    private sealed class Unused : IEmailTransport
    {
        public Task SendAsync(MimeMessage message, CancellationToken ct) => Task.CompletedTask;
    }
}
