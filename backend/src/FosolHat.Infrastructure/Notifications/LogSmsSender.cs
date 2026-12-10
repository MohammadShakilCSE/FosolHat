using FosolHat.Application.Notifications.Interfaces;
using Microsoft.Extensions.Logging;

namespace FosolHat.Infrastructure.Notifications;

/// <summary>
/// Writes each SMS to the log instead of sending it. Used when Sms:Provider is "Log" (the default), so nobody gets
/// real messages from a laptop. Set Sms:Provider to "BulkSmsBd" to send for real.
/// </summary>
public class LogSmsSender : ISmsSender
{
    private readonly ILogger<LogSmsSender> _logger;

    public LogSmsSender(ILogger<LogSmsSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string phoneNumber, string text, CancellationToken cancellationToken)
    {
        // The phone number is left out of the log on purpose (personal data); the text says enough for testing.
        _logger.LogInformation("SMS not sent (Sms:Provider is Log): {Text}", text);
        return Task.CompletedTask;
    }
}
