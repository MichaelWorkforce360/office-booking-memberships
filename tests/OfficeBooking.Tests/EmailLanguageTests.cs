using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MimeKit;
using OfficeBooking.Email;
using OfficeBooking.Scheduling;
using static OfficeBooking.Tests.TestApp;

namespace OfficeBooking.Tests;

public sealed class EmailLanguageTests : IAsyncLifetime
{
    private TestApp app = null!;

    public async ValueTask InitializeAsync() => app = await CreateAsync();

    public ValueTask DisposeAsync() => app.DisposeAsync();

    [Theory]
    [InlineData("en", "Booked: Planning (Spruce)", "Monday", "Your booking has been made.")]
    [InlineData("zh", "预订成功：Planning（Spruce）", "星期一", "您已预订成功。")]
    public async Task A_confirmation_is_in_the_language_of_the_person(string language, string subject, string weekday, string intro)
    {
        var room = await app.ResourceAsync("Spruce");
        var emma = await app.UserAsync("Emma");
        await app.Accounts.SetLanguageAsync(emma.Id, language);
        var booking = await app.Bookings.CreateAsync(As(emma), Request(room, Monday, "10:00", "11:00", "Planning"));
        var options = Options.Create(new EmailOptions { Host = "localhost", From = "office@example.com" });
        var notifier = new EmailNotifier(options, app.Db, app.Settings, new Unused(), NullLogger<EmailNotifier>.Instance);

        var message = await notifier.BuildAsync(BookingChange.Created, [booking.Id], default);

        Assert.Equal(subject, message!.Subject);
        Assert.Contains(intro, message.TextBody, StringComparison.Ordinal);
        Assert.Contains(weekday, message.TextBody, StringComparison.Ordinal);
    }

    private sealed class Unused : IEmailTransport
    {
        public Task SendAsync(MimeMessage message, CancellationToken ct) => Task.CompletedTask;
    }
}
