namespace FosolHat.Application.Identity.Interfaces;

/// <summary>
/// Delivers a login code to a phone. Today only LogOtpSender (Infrastructure) exists (development);
/// a real SMS gateway implementation will be added before going live.
/// </summary>
public interface IOtpSender
{
    /// <param name="phoneNumber">Normalized, e.g. "+8801712345678".</param>
    /// <param name="code">The plain 6-digit code. Never store or log it in production.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    Task SendAsync(string phoneNumber, string code, CancellationToken cancellationToken);
}
