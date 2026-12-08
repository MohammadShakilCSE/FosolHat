using FosolHat.Application.Identity;
using FosolHat.Application.Identity.Interfaces;
using System.Text;
using FosolHat.Domain.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FosolHat.Infrastructure.Identity;

public class JwtTokenService : ITokenService
{
    private readonly JwtSettings _jwtSettings;

    public JwtTokenService(IOptions<IdentitySettings> settings)
    {
        _jwtSettings = settings.Value.Jwt;
    }

    public AccessToken CreateAccessToken(User user, DateTimeOffset now)
    {
        var expiresAt = now.AddMinutes(_jwtSettings.AccessTokenMinutes);
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SigningKey));

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Issuer = _jwtSettings.Issuer,
            Audience = _jwtSettings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [IdentityClaims.UserId] = user.Id.ToString(),
                [IdentityClaims.Role] = user.Role.ToString(),
                [IdentityClaims.PhoneNumber] = user.PhoneNumber,
            },
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256),
        };

        var token = new JsonWebTokenHandler().CreateToken(tokenDescriptor);
        return new AccessToken(token, expiresAt);
    }
}
