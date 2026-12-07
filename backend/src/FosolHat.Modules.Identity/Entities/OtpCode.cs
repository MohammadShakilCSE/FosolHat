using System.Security.Cryptography;
using System.Text;
using FosolHat.SharedKernel;

namespace FosolHat.Modules.Identity.Entities;

/// <summary>
/// A one-time login code sent by SMS. Only a hash of the code is stored, never the code itself.
/// </summary>
public class OtpCode : Entity
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    /// <summary>After this many wrong guesses the code stops working, so nobody can try all 1,000,000 codes.</summary>
    public const int MaxFailedAttempts = 5;

    // Needed by EF Core to load codes from the database.
    private OtpCode()
    {
        PhoneNumber = string.Empty;
        CodeHash = string.Empty;
    }

    public OtpCode(string phoneNumber, string codeHash, DateTimeOffset now)
    {
        PhoneNumber = phoneNumber;
        CodeHash = codeHash;
        CreatedAt = now;
        ExpiresAt = now + Lifetime;
    }

    public string PhoneNumber { get; private set; }
    public string CodeHash { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public int FailedAttempts { get; private set; }
    public DateTimeOffset? UsedAt { get; private set; }

    /// <summary>
    /// Checks a code the user typed (already hashed). A correct code is marked as used; a wrong one counts as a failed attempt.
    /// Returns a result instead of throwing, because the caller must save the changed attempt count either way.
    /// </summary>
    public OtpCheckResult Check(string codeHash, DateTimeOffset now)
    {
        if (UsedAt != null)
        {
            return OtpCheckResult.AlreadyUsed;
        }

        if (now >= ExpiresAt)
        {
            return OtpCheckResult.Expired;
        }

        if (FailedAttempts >= MaxFailedAttempts)
        {
            return OtpCheckResult.TooManyAttempts;
        }

        // Fixed-time comparison: takes the same time whether the first or the last character differs,
        // so an attacker can't learn the code from response times.
        var matches = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(CodeHash),
            Encoding.UTF8.GetBytes(codeHash));

        if (!matches)
        {
            FailedAttempts++;

            if (FailedAttempts >= MaxFailedAttempts)
            {
                return OtpCheckResult.TooManyAttempts;
            }

            return OtpCheckResult.Wrong;
        }

        UsedAt = now;
        return OtpCheckResult.Correct;
    }
}

public enum OtpCheckResult
{
    Correct,
    Wrong,
    Expired,
    TooManyAttempts,
    AlreadyUsed,
}
