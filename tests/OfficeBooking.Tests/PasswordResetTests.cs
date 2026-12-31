using OfficeBooking.Auth;
using static OfficeBooking.Tests.TestApp;

namespace OfficeBooking.Tests;

public sealed class PasswordResetTests : IAsyncLifetime
{
    private TestApp app = null!;

    public async ValueTask InitializeAsync() => app = await CreateAsync();

    public ValueTask DisposeAsync() => app.DisposeAsync();

    [Fact]
    public async Task A_link_works_once_and_for_an_hour()
    {
        var reset = new PasswordReset(app.Db, new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider(), app.Time);
        var emma = await app.UserAsync("Emma");

        var (_, token) = (await reset.RequestAsync(emma.Email))!.Value;
        Assert.Null(await reset.RequestAsync(emma.Email));
        Assert.Null(await reset.RequestAsync("nobody@example.com"));
        Assert.False(await reset.IsValidAsync(token + "x"));
        Assert.True(await reset.CompleteAsync(token, "a-brand-new-password"));
        Assert.False(await reset.CompleteAsync(token, "another-new-password"));
        Assert.Equal(LoginOutcome.Success, (await app.Accounts.LoginAsync(emma.Email, "a-brand-new-password")).Outcome);

        app.Time.Now += PasswordReset.Pause;
        var (_, late) = (await reset.RequestAsync(emma.Email))!.Value;
        app.Time.Now += PasswordReset.Lifetime + TimeSpan.FromMinutes(1);
        Assert.False(await reset.IsValidAsync(late));
    }

    [Fact]
    public async Task A_reset_password_signs_in_after_a_lockout()
    {
        var emma = await app.UserAsync("Emma");
        for (var i = 0; i < AccountService.MaxFailedLogins; i++)
        {
            await app.Accounts.LoginAsync(emma.Email, "wrong-password");
        }

        var password = await app.Accounts.ResetPasswordAsync(emma.Email.ToUpperInvariant());

        Assert.Equal(LoginOutcome.Success, (await app.Accounts.LoginAsync(emma.Email, password!)).Outcome);
        Assert.Null(await app.Accounts.ResetPasswordAsync("nobody@example.com"));
    }
}
