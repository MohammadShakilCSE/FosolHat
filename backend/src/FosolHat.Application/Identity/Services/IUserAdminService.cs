using FosolHat.Application.Identity.Dtos;
using FosolHat.Domain.Identity;

namespace FosolHat.Application.Identity.Services;

/// <summary>
/// Admin use cases for users: list, change role, block and unblock.
/// Throws <see cref="FosolHat.Application.Common.NotFoundException"/> when the user does not exist, and
/// <see cref="FosolHat.Domain.Common.BusinessRuleException"/> when an admin tries to change their own account.
/// </summary>
public interface IUserAdminService
{
    /// <summary>All users, newest first, optionally only one role.</summary>
    Task<List<UserDto>> GetAllAsync(UserRole? role, CancellationToken cancellationToken);

    /// <summary>One user.</summary>
    Task<UserDto> GetAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Gives the user a new role. Takes effect at their next token refresh (within 15 minutes).</summary>
    Task<UserDto> ChangeRoleAsync(Guid userId, UserRole role, CancellationToken cancellationToken);

    /// <summary>Blocks the user and revokes their refresh tokens. Their current access token works until it expires.</summary>
    Task DeactivateAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Lets a blocked user log in again.</summary>
    Task ActivateAsync(Guid userId, CancellationToken cancellationToken);
}
