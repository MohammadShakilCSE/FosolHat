using System.Security.Cryptography;
using System.Text;
using FosolHat.SharedKernel;

namespace FosolHat.Modules.Identity.Entities;

/// <summary>
/// A one-time login code sent by SMS. Only a hash of the code is stored, never the code itself.
/// </summary>
public class OtpCode : Entity
{
    // Needed by EF Core to load codes from the database.
    private OtpCode()
    {
        PhoneNumber = string.Empty;
        CodeHash = string.Empty;
    }

    /// <param name="phoneNumber">Normalized phone number.</param>
    /// <param name="codeHash">See <c>Secrets.HashOtpCode</c>.</param>
    /// <param name="now">Current time.</param>
    /// <param name="lifetime">How long the code works (runtime setting "identity.otp.lifetime_minutes").</param>
    public OtpCode(string phoneNumber, string codeHash, DateTimeOffset now, TimeSpan lifetime)
    {
        PhoneNumber = phoneNumber;
        CodeHash = codeHash;
        CreatedAt = now;
        ExpiresAt = now + lifetime;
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
    /// <param name="codeHash">Hash of the code the user typed.</param>
    /// <param name="now">Current time.</param>
    /// <param name="maxFailedAttempts">
    /// After this many wrong guesses the code stops working, so nobody can try all 1,000,000 codes
    /// (runtime setting "identity.otp.max_wrong_attempts").
    /// </param>
    public OtpCheckResult Check(string codeHash, DateTimeOffset now, int maxFailedAttempts)
    {
        if (UsedAt != null)
        {
            return OtpCheckResult.AlreadyUsed;
        }

        if (now >= ExpiresAt)
        {
            return OtpCheckResult.Expired;
        }

        if (FailedAttempts >= maxFailedAttempts)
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

            if (FailedAttempts >= maxFailedAttempts)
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
