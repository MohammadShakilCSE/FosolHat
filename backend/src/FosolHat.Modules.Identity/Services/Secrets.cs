using System.Security.Cryptography;
using System.Text;

namespace FosolHat.Modules.Identity.Services;

/// <summary>
/// Creates random secrets (SMS codes, refresh tokens) and hashes them for storage.
/// We store only hashes, so someone who reads the database cannot log in as a user.
/// </summary>
public static class Secrets
{
    /// <summary>A random 6-digit code, e.g. "042917". Uses a crypto-safe random generator, not <see cref="Random"/>.</summary>
    public static string NewOtpCode()
    {
        return RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
    }

    /// <summary>A random 256-bit refresh token, URL-safe text.</summary>
    public static string NewRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    /// <summary>SHA-256 of the code together with its phone number, so the same code for two phones has different hashes.</summary>
    public static string HashOtpCode(string phoneNumber, string code)
    {
        return Hash(phoneNumber + ":" + code);
    }

    /// <summary>SHA-256 as 64 lowercase hex characters.</summary>
    public static string Hash(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexStringLower(hash);
    }
}
