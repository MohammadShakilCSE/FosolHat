using FosolHat.Application.Notifications.Interfaces;
using Microsoft.Extensions.Logging;

namespace FosolHat.Infrastructure.Notifications;

/// <summary>
/// Writes each SMS to the log instead of sending it. Used until an SMS gateway is connected, so nobody gets real
/// messages from a laptop. To send for real, add a class for the gateway and register it instead of this one.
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
        _logger.LogInformation("SMS not sent (no gateway connected): {Text}", text);
        return Task.CompletedTask;
    }
}
