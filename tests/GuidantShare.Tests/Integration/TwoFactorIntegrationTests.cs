using System.Net;
using GuidantShare.Core;
using GuidantShare.Tests.Support;

namespace GuidantShare.Tests.Integration;

/// <summary>Sign-in with a second step: password, then a code from the authenticator app or an emailed code.</summary>
[Trait("Category", "Integration")]
public class TwoFactorIntegrationTests : IDisposable
{
    private readonly TestApp _app;
    public TwoFactorIntegrationTests()
    {
        _app = new TestApp(new FakeShareFile());
        _app.Setting("Auth__TwoFactor", "Required");
    }
    public void Dispose() => _app.Dispose();

    private static string Pending(ApiResult r) => r.Json.GetProperty("pendingToken").GetString()!;
    private static List<string> Methods(ApiResult r) => r.Json.GetProperty("methods").EnumerateArray().Select(m => m.GetString()!).ToList();

    private Task<ApiResult> Verify(ApiClient c, ApiResult login, string method, string code, bool remember = false) =>
        c.Post("/api/auth/2fa/verify", new { pendingToken = Pending(login), method, code, remember });

    /// <summary>A user with an authenticator app, signed in the way a person would be (password, then the app's code).</summary>
    private async Task<ApiClient> SignedInAsync(string email, string role = Roles.User)
    {
        await _app.AddUserAsync(email, role);
        await _app.EnrollAuthenticatorAsync(email);
        var c = _app.NewClient(); var login = await c.Login(email);
        var done = await Verify(c, login, "authenticator", await _app.AuthenticatorCodeAsync(email));
        Assert.Equal(HttpStatusCode.OK, done.Status);
        return c;
    }

    [Fact]
    public async Task The_password_alone_does_not_sign_anyone_in()
    {
        await _app.AddUserAsync("a@test.local", Roles.User); await _app.EnrollAuthenticatorAsync("a@test.local");
        var c = _app.NewClient(); var login = await c.Login("a@test.local");
        Assert.Equal(HttpStatusCode.OK, login.Status);
        Assert.Equal("code", login.Json.GetProperty("step").GetString());
        Assert.Equal("authenticator", login.Json.GetProperty("method").GetString());   // the app is the default
        Assert.Equal(new[] { "authenticator", "email" }, Methods(login));              // "Try another way" offers both
        Assert.False(login.Json.TryGetProperty("role", out _));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.Get("/api/auth/me")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.Get("/api/plans")).Status);
    }

    [Fact]
    public async Task A_remembered_browser_skips_the_code_for_14_days_but_still_needs_the_password()
    {
        await _app.AddUserAsync("a@test.local", Roles.User); await _app.EnrollAuthenticatorAsync("a@test.local");
        var c = _app.NewClient(); var login = await c.Login("a@test.local");
        Assert.Equal(HttpStatusCode.OK, (await Verify(c, login, "authenticator", await _app.AuthenticatorCodeAsync("a@test.local"), remember: true)).Status);
        await c.Post("/api/auth/logout");                                        // signed out (or the session ran out), same browser

        var again = await c.Login("a@test.local");                               // password only
        Assert.Equal(HttpStatusCode.OK, again.Status); Assert.Equal(Roles.User, again.Json.GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.OK, (await c.Get("/api/plans")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.Login("a@test.local", "Wrong-password-12")).Status);   // the password is still checked
    }

    [Fact]
    public async Task Without_ticking_remember_the_next_sign_in_asks_for_a_code_again()
    {
        var c = await SignedInAsync("a@test.local");                              // SignedInAsync does not tick remember
        await c.Post("/api/auth/logout");
        Assert.Equal("code", (await c.Login("a@test.local")).Json.GetProperty("step").GetString());
    }

    [Fact]
    public async Task A_different_browser_is_still_asked_for_a_code()
    {
        await _app.AddUserAsync("a@test.local", Roles.User); await _app.EnrollAuthenticatorAsync("a@test.local");
        var mine = _app.NewClient(); var login = await mine.Login("a@test.local");
        await Verify(mine, login, "authenticator", await _app.AuthenticatorCodeAsync("a@test.local"), remember: true);
        Assert.Equal("code", (await _app.NewClient().Login("a@test.local")).Json.GetProperty("step").GetString());
    }

    [Fact]
    public async Task A_password_change_a_two_step_reset_or_sign_out_everywhere_forgets_remembered_browsers()
    {
        var admin = await SignedInAsync("admin@test.local", Roles.SuperAdmin);
        async Task<(ApiClient browser, string id)> Remembered(string email)
        {
            await _app.AddUserAsync(email, Roles.User); await _app.EnrollAuthenticatorAsync(email);
            var c = _app.NewClient(); var l = await c.Login(email);
            await Verify(c, l, "authenticator", await _app.AuthenticatorCodeAsync(email), remember: true);
            await c.Post("/api/auth/logout");
            var id = (await admin.Get("/api/users")).Json.GetProperty("users").EnumerateArray().Single(x => x.GetProperty("email").GetString() == email).GetProperty("id").GetString()!;
            Assert.Equal(Roles.User, (await c.Login(email)).Json.GetProperty("role").GetString());   // remembered: password only
            await c.Post("/api/auth/logout");
            return (c, id);
        }
        var (a, aId) = await Remembered("a@test.local");
        await admin.Post($"/api/users/{aId}/password", new { password = "A-Brand-New-Passphrase-7" });
        Assert.Equal("code", (await a.Login("a@test.local", "A-Brand-New-Passphrase-7")).Json.GetProperty("step").GetString());

        var (b, bId) = await Remembered("b@test.local");
        await admin.Post($"/api/users/{bId}/reset-two-factor");
        Assert.Equal("code", (await b.Login("b@test.local")).Json.GetProperty("step").GetString());

        var (c2, _) = await Remembered("c@test.local");
        await c2.Login("c@test.local");
        Assert.Equal(HttpStatusCode.OK, (await c2.Post("/api/auth/sign-out-everywhere")).Status);
        Assert.Equal("code", (await c2.Login("c@test.local")).Json.GetProperty("step").GetString());
    }

    [Fact]
    public async Task Someone_without_an_authenticator_app_can_do_nothing_but_set_it_up()
    {
        await _app.AddUserAsync("new@test.local", Roles.User);
        var c = _app.NewClient(); var login = await c.Login("new@test.local");
        await Verify(c, login, "email", _app.LatestEmailCode());                          // signed in with the emailed code

        foreach (var path in new[] { "/api/plans", "/api/plans/x/folders/y/files", "/api/plans/x/folders/y/files/z/download", "/api/uploads/1" })
        {
            var r = await c.Get(path);
            Assert.Equal(HttpStatusCode.Forbidden, r.Status); Assert.Equal("two_factor_setup_required", r.Json.GetProperty("code").GetString());
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Post("/api/plans/x/folders/y/uploads")).Status);
        Assert.Equal(HttpStatusCode.OK, (await c.Get("/api/auth/me")).Status);            // what the setup screen needs still works

        var setup = await c.Post("/api/auth/2fa/setup", new { password = TestApp.Password });
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Get("/api/plans")).Status);        // still locked until the first code is accepted
        Assert.Equal(HttpStatusCode.OK, (await c.Post("/api/auth/2fa/confirm", new { code = Totp.Code(setup.Json.GetProperty("key").GetString()!) })).Status);
        Assert.Equal(HttpStatusCode.OK, (await c.Get("/api/plans")).Status);               // now everything works
    }

    [Fact]
    public async Task An_administrator_without_an_authenticator_app_is_locked_out_of_admin_calls_too()
    {
        await _app.AddUserAsync("admin@test.local", Roles.SuperAdmin);
        var c = _app.NewClient(); var login = await c.Login("admin@test.local");
        await Verify(c, login, "email", _app.LatestEmailCode());
        foreach (var path in new[] { "/api/users", "/api/filesync/workflows", "/api/sharefile/status", "/api/audit" })
            Assert.Equal(HttpStatusCode.Forbidden, (await c.Get(path)).Status);
    }

    [Fact]
    public async Task The_authenticator_code_completes_the_sign_in()
    {
        var c = await SignedInAsync("a@test.local");
        var me = await c.Get("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.Status);
        Assert.True(me.Json.GetProperty("twoFactor").GetBoolean()); Assert.True(me.Json.GetProperty("twoFactorRequired").GetBoolean());
    }

    [Fact]
    public async Task A_wrong_code_is_refused_and_five_wrong_codes_lock_the_account()
    {
        await _app.AddUserAsync("a@test.local", Roles.User); await _app.EnrollAuthenticatorAsync("a@test.local");
        var c = _app.NewClient(); var login = await c.Login("a@test.local");
        var first = await Verify(c, login, "authenticator", "000000");
        Assert.Equal(HttpStatusCode.Unauthorized, first.Status); Assert.Contains("didn't work", first.Error);
        for (var i = 0; i < 4; i++) await Verify(c, login, "authenticator", "000000");
        var right = await Verify(c, login, "authenticator", await _app.AuthenticatorCodeAsync("a@test.local"));
        Assert.Equal(HttpStatusCode.Unauthorized, right.Status); Assert.Contains("Too many attempts", right.Error);   // locked, even for the right code
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.Get("/api/auth/me")).Status);
    }

    [Fact]
    public async Task Typing_the_password_again_does_not_give_more_code_guesses()
    {
        await _app.AddUserAsync("a@test.local", Roles.User); await _app.EnrollAuthenticatorAsync("a@test.local");
        var c = _app.NewClient();
        for (var i = 0; i < 4; i++) { var l = await c.Login("a@test.local"); await Verify(c, l, "authenticator", "000000"); }
        var again = await c.Login("a@test.local");
        var fifth = await Verify(c, again, "authenticator", "000000");
        Assert.Contains("Too many attempts", fifth.Error);    // the fifth miss locks it: the counter was never cleared by the password
    }

    [Fact]
    public async Task Try_another_way_emails_a_code_that_signs_in()
    {
        await _app.AddUserAsync("a@test.local", Roles.User); await _app.EnrollAuthenticatorAsync("a@test.local");
        var c = _app.NewClient(); var login = await c.Login("a@test.local");
        Assert.Empty(_app.Email.Sent);                                                  // nothing is emailed unless asked
        var sent = await c.Post("/api/auth/2fa/email-code", new { pendingToken = Pending(login) });
        Assert.True(sent.Json.GetProperty("sent").GetBoolean());
        Assert.Equal("a@test.local", Assert.Single(_app.Email.Sent).To);
        var again = await c.Post("/api/auth/2fa/email-code", new { pendingToken = Pending(login) });
        Assert.False(again.Json.GetProperty("sent").GetBoolean());                      // not more often than every 30 seconds
        Assert.Equal(HttpStatusCode.OK, (await Verify(c, login, "email", _app.LatestEmailCode())).Status);
        Assert.Equal(HttpStatusCode.OK, (await c.Get("/api/auth/me")).Status);
    }

    [Fact]
    public async Task Someone_without_an_authenticator_app_is_emailed_a_code_and_told_to_set_it_up()
    {
        await _app.AddUserAsync("new@test.local", Roles.User);
        var c = _app.NewClient(); var login = await c.Login("new@test.local");
        Assert.Equal("email", login.Json.GetProperty("method").GetString()); Assert.Equal(new[] { "email" }, Methods(login));
        var done = await Verify(c, login, "email", _app.LatestEmailCode());
        Assert.Equal(HttpStatusCode.OK, done.Status);
        Assert.False(done.Json.GetProperty("twoFactor").GetBoolean()); Assert.True(done.Json.GetProperty("twoFactorRequired").GetBoolean());   // the screen then asks them to set the app up
        Assert.Equal(HttpStatusCode.BadRequest, (await Verify(_app.NewClient(), login, "authenticator", "123456")).Status);   // no app yet: that method isn't offered
    }

    [Fact]
    public async Task The_email_option_can_be_turned_off_for_people_who_have_an_app()
    {
        using var app = new TestApp(new FakeShareFile());
        app.Setting("Auth__TwoFactor", "Required"); app.Setting("Auth__AllowEmailCode", "false");
        await app.AddUserAsync("a@test.local", Roles.User); await app.EnrollAuthenticatorAsync("a@test.local");
        var c = app.NewClient(); var login = await c.Login("a@test.local");
        Assert.Equal(new[] { "authenticator" }, Methods(login));
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Post("/api/auth/2fa/email-code", new { pendingToken = Pending(login) })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Verify(c, login, "email", "123456")).Status);
        Assert.Empty(app.Email.Sent);
    }

    [Fact]
    public async Task A_missing_or_forged_sign_in_token_is_refused()
    {
        var c = _app.NewClient();
        foreach (var token in new[] { "", "not-a-token", "CfDJ8AAAAAAAAAAAAAAAAAAAAAA" })
        {
            var v = await c.Post("/api/auth/2fa/verify", new { pendingToken = token, method = "email", code = "123456" });
            Assert.Equal(HttpStatusCode.Unauthorized, v.Status); Assert.Equal("expired", v.Json.GetProperty("code").GetString());
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.Post("/api/auth/2fa/email-code", new { pendingToken = token })).Status);
        }
    }

    [Fact]
    public async Task Setting_up_the_app_needs_the_password_and_a_code_from_the_app_and_keeps_the_session()
    {
        await _app.AddUserAsync("new@test.local", Roles.User);
        var c = _app.NewClient(); var login = await c.Login("new@test.local");
        await Verify(c, login, "email", _app.LatestEmailCode());

        Assert.Equal(HttpStatusCode.BadRequest, (await c.Post("/api/auth/2fa/setup", new { password = "Wrong-password-12" })).Status);
        var setup = await c.Post("/api/auth/2fa/setup", new { password = TestApp.Password });
        Assert.Equal(HttpStatusCode.OK, setup.Status);
        Assert.StartsWith("otpauth://totp/GuidantShare:", setup.Json.GetProperty("uri").GetString());
        Assert.Equal(HttpStatusCode.OK, (await c.Get("/api/auth/me")).Status);                  // still signed in after the key changed
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Post("/api/auth/2fa/confirm", new { code = "000000" })).Status);

        var key = setup.Json.GetProperty("key").GetString()!;                                     // what the person types or scans
        var ok = await c.Post("/api/auth/2fa/confirm", new { code = Totp.Code(key) });
        Assert.Equal(HttpStatusCode.OK, ok.Status); Assert.True(ok.Json.GetProperty("twoFactor").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await c.Get("/api/plans")).Status);

        var next = await _app.NewClient().Login("new@test.local");                                // next time the app is the default
        Assert.Equal("authenticator", next.Json.GetProperty("method").GetString());
    }

    [Fact]
    public async Task An_admin_can_reset_someones_two_step_and_it_signs_them_out()
    {
        var admin = await SignedInAsync("admin@test.local", Roles.SuperAdmin);
        var user = await SignedInAsync("user@test.local");
        var users = await admin.Get("/api/users");
        var row = users.Json.GetProperty("users").EnumerateArray().Single(x => x.GetProperty("email").GetString() == "user@test.local");
        Assert.True(row.GetProperty("twoFactor").GetBoolean());

        Assert.Equal(HttpStatusCode.OK, (await admin.Post($"/api/users/{row.GetProperty("id").GetString()}/reset-two-factor")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await user.Get("/api/plans")).Status);         // their open session ended
        var login = await _app.NewClient().Login("user@test.local");
        Assert.Equal("email", login.Json.GetProperty("method").GetString());                      // back to the emailed code until they set the app up again
    }

    [Fact]
    public async Task Deactivating_or_changing_a_password_ends_open_sessions_at_once()
    {
        var admin = await SignedInAsync("admin@test.local", Roles.SuperAdmin);
        var a = await SignedInAsync("a@test.local"); var b = await SignedInAsync("b@test.local");
        string IdOf(string e) => admin.Get("/api/users").Result.Json.GetProperty("users").EnumerateArray().Single(x => x.GetProperty("email").GetString() == e).GetProperty("id").GetString()!;

        Assert.Equal(HttpStatusCode.OK, (await a.Get("/api/plans")).Status);
        await admin.Patch($"/api/users/{IdOf("a@test.local")}", new { isActive = false });
        Assert.Equal(HttpStatusCode.Unauthorized, (await a.Get("/api/plans")).Status);

        Assert.Equal(HttpStatusCode.OK, (await b.Get("/api/plans")).Status);
        await admin.Post($"/api/users/{IdOf("b@test.local")}/password", new { password = "A-Brand-New-Passphrase-7" });
        Assert.Equal(HttpStatusCode.Unauthorized, (await b.Get("/api/plans")).Status);
    }

    [Fact]
    public async Task A_session_ends_after_the_maximum_length_however_busy_it_is()
    {
        using var app = new TestApp(new FakeShareFile());
        app.Setting("Auth__TwoFactor", "Off"); app.Setting("Auth__MaxSessionSeconds", "1");
        await app.AddUserAsync("a@test.local", Roles.User);
        var c = app.NewClient(); await c.Login("a@test.local");
        Assert.Equal(HttpStatusCode.OK, (await c.Get("/api/plans")).Status);
        await Task.Delay(2200);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.Get("/api/plans")).Status);
    }

    [Fact]
    public async Task Recent_sign_ins_are_listed_for_admins_only()
    {
        var admin = await SignedInAsync("admin@test.local", Roles.SuperAdmin);
        var user = await SignedInAsync("user@test.local");
        await _app.NewClient().Login("user@test.local");            // a password-only attempt
        var audit = await admin.Get("/api/audit");
        var kinds = audit.Json.GetProperty("logins").EnumerateArray().Select(l => l.GetProperty("kind").GetString()).ToList();
        Assert.Contains("login", kinds); Assert.Contains("password_ok", kinds);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.Get("/api/audit")).Status);
    }
}
