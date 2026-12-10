namespace FosolHat.Application.Identity.Services;

/// <summary>Deletes login data nobody needs any more. Run by a background job every hour.</summary>
public interface IIdentityCleanupService
{
    /// <summary>
    /// Deletes SMS login codes older than a day, and refresh tokens that expired more than a week ago.
    /// Safe to run any time and as often as needed.
    /// </summary>
    Task<IdentityCleanupResult> CleanUpAsync(CancellationToken cancellationToken);
}

/// <summary>How many rows one cleanup run deleted.</summary>
public record IdentityCleanupResult(int OtpCodesDeleted, int RefreshTokensDeleted);
