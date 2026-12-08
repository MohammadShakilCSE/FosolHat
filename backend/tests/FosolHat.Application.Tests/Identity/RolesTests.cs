using FosolHat.Domain.Identity;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Xunit;

namespace FosolHat.Application.Tests.Identity;

// The token holds UserRole.ToString(); [Authorize(Roles = Roles.X)] compares it with these strings.
// If they ever differ, the role check silently fails for everyone, so we test it.
public class RolesTests
{
    [Fact]
    public void Role_constants_match_the_UserRole_names()
    {
        Assert.Equal(nameof(UserRole.Buyer), Roles.Buyer);
        Assert.Equal(nameof(UserRole.HubAgent), Roles.HubAgent);
        Assert.Equal(nameof(UserRole.Driver), Roles.Driver);
        Assert.Equal(nameof(UserRole.Ops), Roles.Ops);
        Assert.Equal(nameof(UserRole.Admin), Roles.Admin);
        Assert.Equal(5, Enum.GetValues<UserRole>().Length);
    }
}
