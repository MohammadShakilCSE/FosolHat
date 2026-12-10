namespace FosolHat.Infrastructure.Money.Payments;

/// <summary>
/// Keeps bKash's access token for its lifetime (1 hour), so we don't ask for a new one for every payment
/// (bKash asks merchants not to). One instance for the whole app (singleton).
/// </summary>
public class BkashTokenStore
{
    private readonly object _lock = new();
    private string? _token;
    private DateTimeOffset _expiresAt;

    /// <summary>The token if it is still valid for at least 5 minutes; otherwise null.</summary>
    public string? Get(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_token != null && _expiresAt > now.AddMinutes(5))
            {
                return _token;
            }

            return null;
        }
    }

    public void Set(string token, DateTimeOffset expiresAt)
    {
        lock (_lock)
        {
            _token = token;
            _expiresAt = expiresAt;
        }
    }
}
