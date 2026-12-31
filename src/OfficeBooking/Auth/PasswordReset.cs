using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OfficeBooking.Data;
using OfficeBooking.Domain;

namespace OfficeBooking.Auth;

/// <summary>
/// The links of forgotten passwords. A link is signed and encrypted, lasts an hour and works once: it carries the
/// account's security stamp, which changes with the password. Nothing is stored in the database.
/// </summary>
public sealed class PasswordReset(IDbContextFactory<BookingDbContext> dbFactory, IDataProtectionProvider protection, TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    /// <summary>One message to an account in this time, so that nobody can fill a person's inbox.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromMinutes(2);

    private readonly IDataProtector protector = protection.CreateProtector("password-reset");
    private readonly ConcurrentDictionary<int, DateTimeOffset> sent = new();

    /// <summary>A link's token for the account with the address, or null when none is to get one.</summary>
    public async Task<(User User, string Token)?> RequestAsync(string email, CancellationToken ct = default)
    {
        var normalized = AccountService.NormalizeEmail(email);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == normalized, ct);
        var now = time.GetUtcNow();
        if (user is null || !user.IsActive || !user.HasPassword || user.IsDemo
            || (sent.TryGetValue(user.Id, out var last) && now - last < Pause))
        {
            return null;
        }
        sent[user.Id] = now;
        var expires = (now + Lifetime).ToUnixTimeSeconds();
        return (user, protector.Protect(string.Create(CultureInfo.InvariantCulture, $"{user.Id}|{user.SecurityStamp}|{expires}")));
    }

    public async Task<bool> IsValidAsync(string? token, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await FindAsync(db, token, ct) is not null;
    }

    /// <summary>Sets the password, ends the account's sessions and lifts a lockout. False when the link no longer works.</summary>
    public async Task<bool> CompleteAsync(string? token, string password, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await FindAsync(db, token, ct) is not { } user)
        {
            return false;
        }
        AccountService.SetPassword(user, password);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<User?> FindAsync(BookingDbContext db, string? token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }
        string[] parts;
        try
        {
            parts = protector.Unprotect(token).Split('|');
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
        if (long.Parse(parts[2], CultureInfo.InvariantCulture) < time.GetUtcNow().ToUnixTimeSeconds())
        {
            return null;
        }
        var id = int.Parse(parts[0], CultureInfo.InvariantCulture);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct);
        return user is { IsActive: true } && user.SecurityStamp == parts[1] ? user : null;
    }
}
