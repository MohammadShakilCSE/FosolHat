using FosolHat.Application.Identity.Dtos;
using FosolHat.Domain.Identity;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Identity.Services;

public class UserAdminService : IUserAdminService
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public UserAdminService(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        TimeProvider timeProvider)
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<List<UserDto>> GetAllAsync(UserRole? role, CancellationToken cancellationToken)
    {
        var users = await _userRepository.ListAsync(role, cancellationToken);
        return users.Select(UserDto.From).ToList();
    }

    public async Task<UserDto> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await LoadUserAsync(userId, cancellationToken);
        return UserDto.From(user);
    }

    public async Task<UserDto> ChangeRoleAsync(Guid userId, UserRole role, CancellationToken cancellationToken)
    {
        var user = await LoadUserAsync(userId, cancellationToken);
        EnsureNotCurrentUser(user);

        user.ChangeRole(role);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return UserDto.From(user);
    }

    public async Task DeactivateAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await LoadUserAsync(userId, cancellationToken);
        EnsureNotCurrentUser(user);

        var now = _timeProvider.GetUtcNow();
        user.Deactivate();

        // Without this the user could keep getting new access tokens for up to 30 days.
        var activeTokens = await _refreshTokenRepository.ListActiveForUserAsync(user.Id, now, cancellationToken);
        foreach (var token in activeTokens)
        {
            token.Revoke(now);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ActivateAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await LoadUserAsync(userId, cancellationToken);

        user.Activate();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<User> LoadUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);

        if (user == null)
        {
            throw new NotFoundException("user.not_found", $"User {userId} was not found.");
        }

        return user;
    }

    // Stops an admin from locking themselves out (removing their own Admin role or blocking themselves).
    private void EnsureNotCurrentUser(User user)
    {
        if (user.Id == _currentUser.UserId)
        {
            throw new BusinessRuleException("user.cannot_change_self", "You cannot change your own role or block yourself. Ask another admin.");
        }
    }
}
