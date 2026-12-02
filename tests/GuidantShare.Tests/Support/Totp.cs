using System.Security.Cryptography;

namespace GuidantShare.Tests.Support;

/// <summary>The 6-digit code an authenticator app shows (RFC 6238, 30 second steps), so tests can sign in like a phone would.</summary>
public static class Totp
{
    public static string Code(string base32Key, DateTime? now = null)
    {
        var key = FromBase32(base32Key.Replace(" ", "").ToUpperInvariant());
        var step = (long)((now ?? DateTime.UtcNow) - DateTime.UnixEpoch).TotalSeconds / 30;
        var msg = BitConverter.GetBytes(step);
        if (BitConverter.IsLittleEndian) Array.Reverse(msg);
        using var hmac = new HMACSHA1(key);
        var hash = hmac.ComputeHash(msg);
        var o = hash[^1] & 0x0F;
        var bin = ((hash[o] & 0x7F) << 24) | (hash[o + 1] << 16) | (hash[o + 2] << 8) | hash[o + 3];
        return (bin % 1_000_000).ToString("D6");
    }

    private static byte[] FromBase32(string s)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = new List<byte>(); var buffer = 0; var bits = 0;
        foreach (var ch in s.TrimEnd('='))
        {
            buffer = (buffer << 5) | alphabet.IndexOf(ch); bits += 5;
            if (bits >= 8) { bits -= 8; bytes.Add((byte)((buffer >> bits) & 0xFF)); buffer &= (1 << bits) - 1; }
        }
        return bytes.ToArray();
    }
}
