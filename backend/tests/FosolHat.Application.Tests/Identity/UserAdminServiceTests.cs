using FosolHat.Domain.Identity;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Application.Identity.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Identity;

public class UserAdminServiceTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly UserAdminService _userAdminService;

    public UserAdminServiceTests()
    {
        _currentUser.UserId.Returns(Guid.NewGuid()); // the admin doing the change
        _userAdminService = new UserAdminService(_userRepository, _refreshTokenRepository, _unitOfWork, _currentUser, _timeProvider);
    }

    [Fact]
    public async Task Change_role_saves_the_new_role()
    {
        var user = GivenUser();

        var result = await _userAdminService.ChangeRoleAsync(user.Id, UserRole.Driver, CancellationToken.None);

        Assert.Equal(UserRole.Driver, result.Role);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_admin_cannot_change_their_own_role()
    {
        var user = GivenUser();
        _currentUser.UserId.Returns(user.Id);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _userAdminService.ChangeRoleAsync(user.Id, UserRole.Buyer, CancellationToken.None));

        Assert.Equal("user.cannot_change_self", error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deactivate_blocks_the_user_and_revokes_their_refresh_tokens()
    {
        var user = GivenUser();
        var token = new RefreshToken(user.Id, "hash", _timeProvider.Now, TimeSpan.FromDays(30));
        _refreshTokenRepository.ListActiveForUserAsync(user.Id, _timeProvider.Now, Arg.Any<CancellationToken>()).Returns([token]);

        await _userAdminService.DeactivateAsync(user.Id, CancellationToken.None);

        Assert.False(user.IsActive);
        Assert.True(token.IsRevoked);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Change_role_of_a_missing_user_returns_not_found()
    {
        var error = await Assert.ThrowsAsync<NotFoundException>(
            () => _userAdminService.ChangeRoleAsync(Guid.NewGuid(), UserRole.Ops, CancellationToken.None));

        Assert.Equal("user.not_found", error.Code);
    }

    private User GivenUser()
    {
        var user = new User("+8801712345678", UserRole.Buyer, _timeProvider.Now);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        return user;
    }
}
