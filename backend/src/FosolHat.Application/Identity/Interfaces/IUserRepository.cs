using FosolHat.Domain.Identity;

namespace FosolHat.Application.Identity.Interfaces;

/// <summary>
/// Loads and adds users. Does not save: call <see cref="IIdentityUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IUserRepository
{
    /// <summary>The user, tracked so that changes are saved by the unit of work. Null if it does not exist.</summary>
    Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The user with this normalized phone number (+8801XXXXXXXXX), tracked. Null if nobody has logged in with it yet.</summary>
    Task<User?> GetByPhoneNumberAsync(string phoneNumber, CancellationToken cancellationToken);

    /// <summary>Read-only list (changes are NOT saved), newest first, optionally only one role.</summary>
    Task<List<User>> ListAsync(UserRole? role, CancellationToken cancellationToken);

    /// <summary>Read-only: the users with these ids. Unknown ids are left out.</summary>
    Task<List<User>> ListByIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>Marks a new user to be inserted on the next save.</summary>
    void Add(User user);
}
