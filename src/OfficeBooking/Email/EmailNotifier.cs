using System.Globalization;
using System.Threading.Channels;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;
using OfficeBooking.Calendar;
using OfficeBooking.Data;
using OfficeBooking.Domain;
using OfficeBooking.Localization;
using OfficeBooking.Scheduling;

namespace OfficeBooking.Email;

/// <summary>Sends one email message. Replaced in tests.</summary>
public interface IEmailTransport
{
    Task SendAsync(MimeMessage message, CancellationToken ct);
}

public sealed class SmtpTransport(IOptions<EmailOptions> options) : IEmailTransport
{
    public async Task SendAsync(MimeMessage message, CancellationToken ct)
    {
        var o = options.Value;
        using var client = new SmtpClient();
        var security = o.Security switch
        {
            SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
            SmtpSecurity.SslOnConnect => SecureSocketOptions.SslOnConnect,
            SmtpSecurity.None => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTlsWhenAvailable,
        };
        await client.ConnectAsync(o.Host!, o.Port, security, ct);
        if (!string.IsNullOrEmpty(o.Username))
        {
            await client.AuthenticateAsync(o.Username, o.Password ?? "", ct);
        }
        await client.SendAsync(message, ct);
        await client.DisconnectAsync(true, ct);
    }
}

/// <summary>The transport of isolated mode: it refuses every message without a connection to a mail server.</summary>
public sealed class RefusingTransport : IEmailTransport
{
    public Task SendAsync(MimeMessage message, CancellationToken ct) =>
        Task.FromException(new InvalidOperationException("Isolated mode: email is off."));
}

/// <summary>
/// Sends booking confirmations and cancellations by email, with an iCalendar attachment, to organizers who have
/// not turned them off. Messages are queued and sent in the background, so a slow or unavailable mail server never
/// delays a booking. Does nothing when email is not configured. The demo data of Business Suite never sends
/// email: its bookings are left out, and so are its fictitious users, whose addresses end in .invalid.
/// </summary>
public sealed class EmailNotifier(
    IOptions<EmailOptions> options,
    IDbContextFactory<BookingDbContext> dbFactory,
    SettingsService settings,
    IEmailTransport transport,
    ILogger<EmailNotifier> logger) : BackgroundService, IBookingNotifier, IMembershipNotifier
{
    private readonly Channel<(BookingChange Change, IReadOnlyList<int> Ids, bool Membership)> queue =
        Channel.CreateBounded<(BookingChange, IReadOnlyList<int>, bool)>(new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest });

    public void Enqueue(BookingChange change, IReadOnlyList<int> bookingIds)
    {
        if (options.Value.Enabled && bookingIds.Count > 0)
        {
            queue.Writer.TryWrite((change, bookingIds, false));
        }
    }

    public void Enqueue(BookingChange change, int membershipId)
    {
        if (options.Value.Enabled)
        {
            queue.Writer.TryWrite((change, [membershipId], true));
        }
    }

    private readonly Channel<(int UserId, MimeMessage Message)> accountQueue =
        Channel.CreateBounded<(int, MimeMessage)>(new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropOldest });

    /// <summary>Whether a link to reset a password can be sent: it needs email and the application's public address.</summary>
    public bool CanSendPasswordReset => options.Value.Enabled && !string.IsNullOrWhiteSpace(options.Value.AppUrl);

    /// <summary>Queued like the others, so that the page answers as fast whether or not the account exists.</summary>
    public void EnqueuePasswordReset(User user, string token)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (CanSendPasswordReset)
        {
            accountQueue.Writer.TryWrite((user.Id, BuildPasswordReset(user, token)));
        }
    }

    /// <summary>The message with the link. The link's address comes from the settings, never from the request.</summary>
    public MimeMessage BuildPasswordReset(User user, string token)
    {
        ArgumentNullException.ThrowIfNull(user);
        var o = options.Value;
        var language = user.Locale;
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(string.IsNullOrWhiteSpace(o.FromName) ? Text.Get(language, "app.name") : o.FromName, o.From!));
        message.To.Add(new MailboxAddress(user.Name, user.Email));
        message.Subject = Text.Get(language, "email.reset.subject");
        message.Body = EmailBody.Create(
            language, Text.Format(language, "email.greeting", user.Name), Text.Get(language, "email.reset.intro"),
            [(Text.Get(language, "user.email"), user.Email)],
            $"{o.AppUrl!.TrimEnd('/')}/reset-password?token={Uri.EscapeDataString(token)}",
            Text.Get(language, "email.reset.button"), Text.Get(language, "email.reset.footer"));
        return message;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(SendBookingMailAsync(stoppingToken), SendAccountMailAsync(stoppingToken));

    private async Task SendAccountMailAsync(CancellationToken stoppingToken)
    {
        await foreach (var (userId, message) in accountQueue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await transport.SendAsync(message, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.EmailFailed(logger, ex, [userId]);
            }
        }
    }

    private async Task SendBookingMailAsync(CancellationToken stoppingToken)
    {
        await foreach (var (change, ids, membership) in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                var built = membership
                    ? await BuildMembershipAsync(change, ids[0], stoppingToken)
                    : await BuildAsync(change, ids, stoppingToken);
                if (built is { } message)
                {
                    await transport.SendAsync(message, stoppingToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Ids only: the log never contains titles, notes or addresses.
                Log.EmailFailed(logger, ex, ids);
            }
        }
    }

    /// <summary>The message about the change of the bookings, or null when no one is to get one.</summary>
    public async Task<MimeMessage?> BuildAsync(BookingChange change, IReadOnlyList<int> ids, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ids);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var bookings = await db.Bookings.AsNoTracking().Include(b => b.Resource).Include(b => b.Organizer)
            .Where(b => ids.Contains(b.Id) && !b.IsDemo).OrderBy(b => b.StartUtc).ToListAsync(ct);
        var organizer = bookings.FirstOrDefault()?.Organizer;
        if (organizer is null || !WantsEmail(organizer))
        {
            return null;
        }

        var o = options.Value;
        var language = organizer.Locale;
        var clock = settings.Clock;
        var first = bookings[0];
        var subjectKey = change switch
        {
            BookingChange.Created => "email.subject.created",
            BookingChange.Updated => "email.subject.updated",
            _ => "email.subject.cancelled",
        };

        var culture = Text.Culture(language);
        var details = new List<(string, string)>
        {
            (Text.Get(language, "booking.title"), first.Title),
            (Text.Get(language, "booking.resource"), Where(first.Resource, language)),
        };
        foreach (var booking in bookings)
        {
            var start = clock.ToLocal(booking.StartUtc);
            var end = clock.ToLocal(booking.EndUtc);
            details.Add((Text.Get(language, "email.when"), $"{start.ToString("D", culture)}, {start:HH:mm}–{end:HH:mm}"));
        }
        var link = string.IsNullOrWhiteSpace(o.AppUrl) ? null : $"{o.AppUrl.TrimEnd('/')}/bookings/{first.Id}";

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(string.IsNullOrWhiteSpace(o.FromName) ? Text.Get(language, "app.name") : o.FromName, o.From!));
        message.To.Add(new MailboxAddress(organizer.Name, organizer.Email));
        message.Subject = Text.Format(language, subjectKey, first.Title, first.Resource.NameIn(language));

        var cancelled = change == BookingChange.Cancelled;
        var ics = ICalendar.Write(
            bookings.Select(b => new IcsEvent(b.Uid, b.Sequence, b.StartUtc, b.EndUtc, b.Title, Where(b.Resource, language), b.Notes, cancelled, clock.UtcNow)),
            first.Resource.NameIn(language),
            cancelled ? "CANCEL" : "PUBLISH");
        message.Body = EmailBody.Create(
            language, Text.Format(language, "email.greeting", organizer.Name),
            Text.Get(language, subjectKey.Replace("subject", "intro", StringComparison.Ordinal)),
            details, link, Text.Get(language, "email.view"), Text.Get(language, "email.footer"),
            ("booking.ics", System.Text.Encoding.UTF8.GetBytes(ics), ContentType.Parse(ICalendar.ContentType)));
        return message;
    }

    /// <summary>The message about a new, shortened or cancelled membership, or null when no one is to get one.</summary>
    public async Task<MimeMessage?> BuildMembershipAsync(BookingChange change, int id, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var membership = await db.Memberships.AsNoTracking().Include(m => m.Resource).Include(m => m.Member)
            .SingleOrDefaultAsync(m => m.Id == id, ct);
        if (membership is null || !WantsEmail(membership.Member))
        {
            return null;
        }

        var o = options.Value;
        var member = membership.Member;
        var language = member.Locale;
        var kind = change switch
        {
            BookingChange.Created => "created",
            BookingChange.Cancelled => "cancelled",
            _ => "ended",
        };
        var culture = Text.Culture(language);
        var type = membership.Resource.Type;
        var details = new List<(string, string)>
        {
            (Text.Get(language, "booking.resource"), Where(membership.Resource, language)),
            (Text.Get(language, "membership.term"), membership.Months == 0
                ? Text.Get(language, $"resource.types.{type}")
                : Text.Format(language, "membership.months", membership.Months)),
            (Text.Get(language, "membership.start"), membership.StartDate.ToString("D", culture)),
            (Text.Get(language, "email.membership.last_day"), membership.EndDate.ToString("D", culture)),
        };
        // A price matters when something is taken, not when it ends.
        if (change == BookingChange.Created && membership.Price is { } price)
        {
            var amount = "$" + price.ToString("N2", CultureInfo.InvariantCulture);
            details.Add((Text.Get(language, "email.price"),
                membership.Months == 0 ? amount : Text.Format(language, "email.per_month", amount)));
        }
        var link = string.IsNullOrWhiteSpace(o.AppUrl) ? null : $"{o.AppUrl.TrimEnd('/')}/memberships";

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(string.IsNullOrWhiteSpace(o.FromName) ? Text.Get(language, "app.name") : o.FromName, o.From!));
        message.To.Add(new MailboxAddress(member.Name, member.Email));
        message.Subject = Text.Format(language, $"email.membership.subject.{kind}", membership.Resource.NameIn(language));
        message.Body = EmailBody.Create(
            language, Text.Format(language, "email.greeting", member.Name), Text.Get(language, $"email.membership.intro.{kind}"),
            details, link, Text.Get(language, "email.view"), Text.Get(language, "email.footer"));
        return message;
    }

    private static bool WantsEmail(User user) =>
        user.IsActive && user.EmailConfirmations && !user.IsDemo && !user.Email.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase);

    private static string Where(Resource resource, string language) =>
        string.IsNullOrWhiteSpace(resource.LocationIn(language))
            ? resource.NameIn(language)
            : $"{resource.NameIn(language)}, {resource.LocationIn(language)}";
}
