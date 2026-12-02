using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using GuidantShare.Data;

namespace GuidantShare.Api.Services;

/// <summary>Sign-in security settings (the "Auth" section of the configuration).</summary>
public class AuthOptions
{
    /// <summary>"Required" (default): everyone needs a second step after the password. "Off" exists only for development and tests.</summary>
    public string TwoFactor { get; set; } = "Required";
    /// <summary>Lets users who have an authenticator app also choose an emailed code. Users without one can always use the emailed code to get in and set the app up.</summary>
    public bool AllowEmailCode { get; set; } = true;
    /// <summary>A session ends this long after sign-in however busy it is (it also ends after 60 idle minutes).</summary>
    public int MaxSessionSeconds { get; set; } = 12 * 60 * 60;

    public bool TwoFactorRequired => !string.Equals(TwoFactor, "Off", StringComparison.OrdinalIgnoreCase);

    /// <summary>A real server must never run without the second step.</summary>
    public void EnsureSafe(IHostEnvironment env)
    {
        if (!TwoFactorRequired && !env.IsDevelopment())
            throw new InvalidOperationException("Auth:TwoFactor=Off is for development only. Remove it so everyone signs in with a second step.");
    }
}

/// <summary>
/// "Remember me on this device for 14 days": a signed, time-limited cookie that is valid only for one account and only while that
/// account's security stamp is unchanged. A password change or reset, a two-step reset, a deactivation or "sign out everywhere"
/// changes the stamp, which forgets every device at once. It never signs anyone in by itself: the password is still needed.
/// </summary>
public class TrustedDevice
{
    public const string CookieName = "sfw.trusted";
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);
    private readonly ITimeLimitedDataProtector _protector;
    public TrustedDevice(IDataProtectionProvider provider) =>
        _protector = provider.CreateProtector("GuidantShare.TrustedDevice.v1").ToTimeLimitedDataProtector();

    private static string Payload(AppUser u) => $"{u.Id}|{u.SecurityStamp}";

    public bool IsTrusted(string? token, AppUser u)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        try { return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(_protector.Unprotect(token)), Encoding.UTF8.GetBytes(Payload(u))); }
        catch { return false; }
    }

    public void Remember(HttpContext ctx, AppUser u) =>
        ctx.Response.Cookies.Append(CookieName, _protector.Protect(Payload(u), Lifetime), new CookieOptions
        {
            HttpOnly = true, Secure = ctx.Request.IsHttps, SameSite = SameSiteMode.Lax, MaxAge = Lifetime, Path = "/api/auth", IsEssential = true
        });
}

/// <summary>
/// Proves "this person just typed the right password" between the password step and the code step, without signing them in.
/// A signed, time-limited token (5 minutes) holding only the user id.
/// </summary>
public class PendingLogin
{
    private readonly ITimeLimitedDataProtector _protector;
    public PendingLogin(IDataProtectionProvider provider) =>
        _protector = provider.CreateProtector("GuidantShare.PendingLogin.v1").ToTimeLimitedDataProtector();

    public string Create(string userId) => _protector.Protect(userId, TimeSpan.FromMinutes(5));

    /// <summary>The user id, or null when the token is missing, altered or expired.</summary>
    public string? Read(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        try { return _protector.Unprotect(token); } catch { return null; }
    }
}
