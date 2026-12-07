using FosolHat.Modules.Identity;
using FosolHat.SharedKernel;

namespace FosolHat.Api;

/// <summary>
/// <see cref="ICurrentUser"/> for HTTP requests: reads the user from the access token of the current request.
/// Modules depend on ICurrentUser (SharedKernel), not on HttpContext, so services stay testable.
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
