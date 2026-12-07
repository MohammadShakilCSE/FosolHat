using FosolHat.Modules.Identity.Entities;
using Xunit;

namespace FosolHat.Modules.Identity.Tests;

public class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_token_expires_after_its_lifetime()
    {
        var token = new RefreshToken(Guid.NewGuid(), "hash", Now, TimeSpan.FromDays(30));

        Assert.False(token.IsExpired(Now.AddDays(29)));
        Assert.True(token.IsExpired(Now.AddDays(30)));
    }

    [Fact]
    public void Revoking_twice_keeps_the_first_time()
    {
        var token = new RefreshToken(Guid.NewGuid(), "hash", Now, TimeSpan.FromDays(30));

        token.Revoke(Now.AddHours(1));
        token.Revoke(Now.AddHours(2));

        Assert.True(token.IsRevoked);
        Assert.Equal(Now.AddHours(1), token.RevokedAt);
    }
}
