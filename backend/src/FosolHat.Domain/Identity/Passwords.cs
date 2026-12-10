using System.Security.Cryptography;
using System.Text;

namespace FosolHat.Domain.Identity;

/// <summary>
/// Hashes and checks passwords with PBKDF2-SHA256 and a random salt per password.
/// Only the hash is stored, in the form "pbkdf2-sha256$iterations$salt$hash" (salt and hash in Base64),
/// so the number of iterations can be raised later without breaking existing passwords.
/// </summary>
public static class Passwords
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    // OWASP's recommendation for PBKDF2-SHA256 (2023). Slow on purpose: makes guessing a stolen hash expensive.
    private const int Iterations = 600_000;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const string Prefix = "pbkdf2-sha256";

    /// <summary>A new hash of the password, with a fresh random salt.</summary>
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, HashBytes);
        return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>True when the password matches the stored hash.</summary>
    public static bool Verify(string password, string storedHash)
    {
        var parts = storedHash.Split('$');
        if (parts.Length != 4 || parts[0] != Prefix || !int.TryParse(parts[1], out var iterations))
        {
            return false;
        }

        var salt = Convert.FromBase64String(parts[2]);
        var expected = Convert.FromBase64String(parts[3]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, expected.Length);

        // Takes the same time whether the first or the last byte differs, so timing tells an attacker nothing.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
