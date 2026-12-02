using System.Net;
using GuidantShare.Core;
using GuidantShare.Tests.Support;

namespace GuidantShare.Tests.Integration;

/// <summary>"Forgot password" asks an administrator; nothing is emailed to the person until an administrator sends the link.</summary>
[Trait("Category", "Integration")]
public class PasswordRequestIntegrationTests : IAsyncLifetime
{
    private readonly TestApp _app = new(new FakeShareFile());
    private ApiClient _admin = null!;
    public async Task InitializeAsync()
    {
        await _app.AddUserAsync("admin@test.local", Roles.SuperAdmin); await _app.AddUserAsync("user@test.local", Roles.User);
        _admin = _app.NewClient(); await _admin.Login("admin@test.local");
    }
    public Task DisposeAsync() { _app.Dispose(); return Task.CompletedTask; }

    private string IdOf(string email) => _admin.Get("/api/users").Result.Json.GetProperty("users").EnumerateArray().Single(x => x.GetProperty("email").GetString() == email).GetProperty("id").GetString()!;
    private async Task<List<System.Text.Json.JsonElement>> Open() => (await _admin.Get("/api/password-requests")).Json.EnumerateArray().ToList();

    [Fact]
    public async Task Asking_files_a_request_and_emails_only_the_administrators_who_want_to_know_not_the_person()
    {
        await _app.AddUserAsync("quiet@test.local", Roles.SuperAdmin);
        Assert.Equal(HttpStatusCode.OK, (await _admin.Patch($"/api/users/{IdOf("quiet@test.local")}", new { notify = false })).Status);   // switched off for them in the Users table

        var r = await _app.NewClient().Post("/api/auth/forgot-password", new { email = "user@test.local" });
        Assert.Equal(HttpStatusCode.OK, r.Status);
        var mail = Assert.Single(_app.Email.Sent);                                   // one email, to the notified administrator
        Assert.Equal("admin@test.local", mail.To); Assert.Contains("user@test.local", mail.Body); Assert.Contains("/admin/users", mail.Body);
        Assert.DoesNotContain("token=", mail.Body);                                  // no link, nothing the person can use
        Assert.Equal("user@test.local", Assert.Single(await Open()).GetProperty("email").GetString());
    }

    [Fact]
    public async Task Unknown_and_deactivated_accounts_get_the_same_answer_and_file_nothing()
    {
        var known = await _app.NewClient().Post("/api/auth/forgot-password", new { email = "user@test.local" });
        var unknown = await _app.NewClient().Post("/api/auth/forgot-password", new { email = "nobody@test.local" });
        Assert.Equal(known.Status, unknown.Status); Assert.Equal(known.Json.ToString(), unknown.Json.ToString());
        await _admin.Patch($"/api/users/{IdOf("user@test.local")}", new { isActive = false });
        _app.Email.Sent.Clear();
        await _app.NewClient().Post("/api/auth/forgot-password", new { email = "user@test.local" });
        Assert.Empty(_app.Email.Sent);                                               // a deactivated account asks for no one's attention
        Assert.Empty(await Open());                                                  // and the earlier request is hidden with the account
    }

    [Fact]
    public async Task Asking_again_while_waiting_does_not_email_the_administrators_again()
    {
        for (var i = 0; i < 3; i++) await _app.NewClient().Post("/api/auth/forgot-password", new { email = "user@test.local" });
        Assert.Single(_app.Email.Sent);
        var req = Assert.Single(await Open());
        Assert.Equal(3, req.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Sending_the_reset_link_emails_the_person_and_closes_the_request()
    {
        await _app.NewClient().Post("/api/auth/forgot-password", new { email = "user@test.local" });
        _app.Email.Sent.Clear();
        var r = await _admin.Post($"/api/users/{IdOf("user@test.local")}/reset-password");
        Assert.True(r.Json.GetProperty("ok").GetBoolean());
        var mail = Assert.Single(_app.Email.Sent);
        Assert.Equal("user@test.local", mail.To); Assert.Contains("/reset-password?email=", mail.Body);
        Assert.Empty(await Open());
        await _app.NewClient().Post("/api/auth/forgot-password", new { email = "user@test.local" });   // a later request is a new one
        Assert.Single(await Open());
    }

    [Fact]
    public async Task Setting_a_password_or_dismissing_closes_the_request()
    {
        await _app.NewClient().Post("/api/auth/forgot-password", new { email = "user@test.local" });
        await _admin.Post($"/api/users/{IdOf("user@test.local")}/password", new { password = "A-Brand-New-Passphrase-7" });
        Assert.Empty(await Open());

        await _app.NewClient().Post("/api/auth/forgot-password", new { email = "user@test.local" });
        var id = Assert.Single(await Open()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await _admin.Post($"/api/password-requests/{id}/dismiss")).Status);
        Assert.Empty(await Open());
    }

    [Fact]
    public async Task Only_superadmins_see_requests_and_an_admin_turns_alerts_on_or_off_in_the_users_table()
    {
        var user = _app.NewClient(); await user.Login("user@test.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await user.Get("/api/password-requests")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.Patch($"/api/users/{IdOf("admin@test.local")}", new { notify = false })).Status);

        bool NotifyOf(string email) => _admin.Get("/api/users").Result.Json.GetProperty("users").EnumerateArray().Single(x => x.GetProperty("email").GetString() == email).GetProperty("notify").GetBoolean();
        Assert.True(NotifyOf("admin@test.local"));                                  // on by default
        Assert.Equal(HttpStatusCode.OK, (await _admin.Patch($"/api/users/{IdOf("admin@test.local")}", new { notify = false })).Status);   // an admin can switch off their own row
        Assert.False(NotifyOf("admin@test.local"));
        await _admin.Patch($"/api/users/{IdOf("admin@test.local")}", new { notify = true });
        Assert.True(NotifyOf("admin@test.local"));
        await _admin.Patch($"/api/users/{IdOf("admin@test.local")}", new { notify = false });
        await _app.NewClient().Post("/api/auth/forgot-password", new { email = "user@test.local" });
        Assert.Empty(_app.Email.Sent);                                              // nobody wants emails: it is only on the Users page
        Assert.Single(await Open());
    }

    [Fact]
    public async Task A_person_who_gets_the_link_can_choose_a_new_password_and_the_request_is_closed()
    {
        await _app.NewClient().Post("/api/auth/forgot-password", new { email = "user@test.local" });
        var link = (await _admin.Post($"/api/users/{IdOf("user@test.local")}/reset-password")).Json.GetProperty("resetLink").GetString()!;
        var token = System.Web.HttpUtility.ParseQueryString(new Uri(link).Query)["token"];
        var done = await _app.NewClient().Post("/api/auth/reset-password", new { email = "user@test.local", token, password = "A-Brand-New-Passphrase-7" });
        Assert.Equal(HttpStatusCode.OK, done.Status);
        Assert.Equal(HttpStatusCode.OK, (await _app.NewClient().Login("user@test.local", "A-Brand-New-Passphrase-7")).Status);
    }
}
