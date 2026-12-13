using FosolHat.Domain.Identity;

namespace FosolHat.Application.Identity.Interfaces;

/// <summary>
/// Loads and adds SMS login codes. Does not save: call <see cref="IIdentityUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IOtpCodeRepository
{
    /// <summary>The most recent code sent to this phone number, tracked. Older codes no longer count. Null if none.</summary>
    Task<OtpCode?> GetLatestAsync(string phoneNumber, CancellationToken cancellationToken);

    /// <summary>How many codes were sent to this phone number since the given time (for the hourly limit).</summary>
    Task<int> CountCreatedSinceAsync(string phoneNumber, DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>How many codes were sent to all phone numbers together since the given time (for the SMS budget).</summary>
    Task<int> CountAllCreatedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes every code created before the given time, straight away (no save needed). Returns how many were deleted.
    /// </summary>
    Task<int> DeleteCreatedBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken);

    /// <summary>Marks a new code to be inserted on the next save.</summary>
    void Add(OtpCode otpCode);
}
