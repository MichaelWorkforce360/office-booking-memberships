using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MimeKit;
using OfficeBooking.Email;
using OfficeBooking.Scheduling;
using static OfficeBooking.Tests.TestApp;

namespace OfficeBooking.Tests;

public sealed class EmailBodyTests : IAsyncLifetime
{
    private TestApp app = null!;

    public async ValueTask InitializeAsync() => app = await CreateAsync();

    public ValueTask DisposeAsync() => app.DisposeAsync();

    private sealed class NoTransport : IEmailTransport
    {
        public Task SendAsync(MimeMessage message, CancellationToken ct) => Task.CompletedTask;
    }

    [Fact]
    public async Task A_confirmation_carries_the_logo_and_encodes_what_people_typed()
    {
        var emma = await app.UserAsync("Emma");
        var room = await app.Admin.SaveResourceAsync(null, new ResourceForm { Name = "Room" });
        var booking = await app.Bookings.CreateAsync(As(emma), Request(room, Monday, "10:00", "11:00", "<b>Plans</b>"));
        var notifier = new EmailNotifier(Options.Create(new EmailOptions { Host = "smtp.example.com", From = "booking@example.com" }),
            app.Db, app.Settings, new NoTransport(), NullLogger<EmailNotifier>.Instance);

        var message = (await notifier.BuildAsync(BookingChange.Created, [booking.Id], default))!;

        var logo = Assert.Single(message.BodyParts.OfType<MimePart>(), p => p.ContentType.IsMimeType("image", "png"));
        Assert.Contains($"cid:{logo.ContentId}", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;Plans&lt;/b&gt;", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("<b>Plans</b>", message.TextBody, StringComparison.Ordinal);
        Assert.Single(message.Attachments.OfType<MimePart>(), p => p.FileName == "booking.ics");
    }
}
