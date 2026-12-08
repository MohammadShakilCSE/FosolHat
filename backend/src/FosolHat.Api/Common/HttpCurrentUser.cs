using FosolHat.Application.Identity;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;

namespace FosolHat.Api.Common;

/// <summary>
/// <see cref="ICurrentUser"/> for HTTP requests: reads the user from the access token of the current request.
/// Services depend on ICurrentUser (Application), not on HttpContext, so services stay testable.
/// </summary>
public sealed class HttpCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId
    {
        get
        {
            var value = _httpContextAccessor.HttpContext?.User.FindFirst(IdentityClaims.UserId)?.Value;

            if (Guid.TryParse(value, out var userId))
            {
                return userId;
            }

            return null;
        }
    }

    public bool IsInRole(string role)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        return user != null && user.IsInRole(role);
    }
}
