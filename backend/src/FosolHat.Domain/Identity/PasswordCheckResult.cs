namespace FosolHat.Domain.Identity;

/// <summary>The outcome of <see cref="User.CheckPassword"/>.</summary>
public enum PasswordCheckResult
{
    Correct,
    Wrong,

    /// <summary>The user has no password yet (accounts from before passwords, or created by SMS only).</summary>
    NotSet,

    /// <summary>Too many wrong passwords: the account is locked for a while. The password was not checked.</summary>
    LockedOut,
}
