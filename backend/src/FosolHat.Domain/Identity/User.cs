using FosolHat.Domain.Common;

namespace FosolHat.Domain.Identity;

/// <summary>
/// Someone who can log in with their phone number and password (plus an SMS code when OTP is switched on).
/// Created the first time a phone number sets a password.
/// </summary>
public class User : Entity
{
    // Needed by EF Core to load users from the database.
    private User()
    {
        PhoneNumber = string.Empty;
    }

    public User(string phoneNumber, UserRole role, DateTimeOffset now)
    {
        PhoneNumber = phoneNumber;
        Role = role;
        IsActive = true;
        CreatedAt = now;
    }

    /// <summary>Always in the format +8801XXXXXXXXX (see <see cref="Common.PhoneNumber"/>).</summary>
    public string PhoneNumber { get; private set; }
    public UserRole Role { get; private set; }

    /// <summary>Deactivated users cannot log in or refresh their tokens.</summary>
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }

    /// <summary>The password hash (see <see cref="Passwords"/>), or null when the user has not set a password yet.</summary>
    public string? PasswordHash { get; private set; }

    /// <summary>Wrong passwords in a row since the last correct one or the last lock-out.</summary>
    public int FailedPasswordAttempts { get; private set; }

    /// <summary>Until when logging in with a password is refused after too many wrong ones. Null = not locked.</summary>
    public DateTimeOffset? LockedUntil { get; private set; }

    /// <summary>When the password was last set, or null if never.</summary>
    public DateTimeOffset? PasswordChangedAt { get; private set; }

    /// <summary>Sets a new password (plain text in, only the hash is kept) and lifts any lock-out.</summary>
    public void SetPassword(string password, DateTimeOffset now)
    {
        if (password.Length < Passwords.MinLength || password.Length > Passwords.MaxLength)
        {
            throw new BusinessRuleException(
                "password.invalid_length", $"The password must be {Passwords.MinLength} to {Passwords.MaxLength} characters.");
        }

        PasswordHash = Passwords.Hash(password);
        FailedPasswordAttempts = 0;
        LockedUntil = null;
        PasswordChangedAt = now;
    }

    /// <summary>
    /// Checks a login password. After <paramref name="maxWrongAttempts"/> wrong ones in a row the account is locked for
    /// <paramref name="lockout"/>, so nobody can try password after password.
    /// </summary>
    public PasswordCheckResult CheckPassword(string password, DateTimeOffset now, int maxWrongAttempts, TimeSpan lockout)
    {
        if (LockedUntil != null && now < LockedUntil)
        {
            return PasswordCheckResult.LockedOut;
        }

        if (PasswordHash == null)
        {
            return PasswordCheckResult.NotSet;
        }

        if (Passwords.Verify(password, PasswordHash))
        {
            FailedPasswordAttempts = 0;
            LockedUntil = null;
            return PasswordCheckResult.Correct;
        }

        FailedPasswordAttempts++;
        if (FailedPasswordAttempts >= maxWrongAttempts)
        {
            LockedUntil = now + lockout;
            FailedPasswordAttempts = 0;
        }

        return PasswordCheckResult.Wrong;
    }

    public void RecordLogin(DateTimeOffset now)
    {
        LastLoginAt = now;
    }

    public void ChangeRole(UserRole role)
    {
        Role = role;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }
}
