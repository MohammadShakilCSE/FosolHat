using FosolHat.Application.Identity.Interfaces;
using Microsoft.Extensions.Logging;

namespace FosolHat.Infrastructure.Identity;

/// <summary>
/// DEVELOPMENT ONLY: writes the code to the log instead of sending an SMS, so you can log in locally.
/// Used only when "Identity:LogOtpCodesInsteadOfSending" is true.
/// </summary>
public class LogOtpSender : IOtpSender
{
    private readonly ILogger<LogOtpSender> _logger;

    public LogOtpSender(ILogger<LogOtpSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string phoneNumber, string code, CancellationToken cancellationToken)
    {
        _logger.LogWarning("DEVELOPMENT ONLY - no SMS sent. Login code for {PhoneNumber}: {OtpCode}", phoneNumber, code);
        return Task.CompletedTask;
    }
}
