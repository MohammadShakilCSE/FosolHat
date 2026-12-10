using FosolHat.Application.Common;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Application.Notifications.Interfaces;
using Microsoft.Extensions.Logging;

namespace FosolHat.Infrastructure.Common.Sms;

/// <summary>
/// Sends login codes as an SMS through the same gateway as every other message. Login codes are sent
/// straight away (not through the notification outbox): the person is waiting on the login page.
/// </summary>
public class SmsOtpSender : IOtpSender
{
    private readonly ISmsSender _smsSender;
    private readonly ILogger<SmsOtpSender> _logger;

    public SmsOtpSender(ISmsSender smsSender, ILogger<SmsOtpSender> logger)
    {
        _smsSender = smsSender;
        _logger = logger;
    }

    /// <exception cref="ServiceUnavailableException">"otp.sms_failed" (503) when the gateway refuses the SMS or can't be reached.</exception>
    public async Task SendAsync(string phoneNumber, string code, CancellationToken cancellationToken)
    {
        var text = $"ফসল হাট লগইন কোড: {code}। কাউকে এই কোড বলবেন না।";

        try
        {
            await _smsSender.SendAsync(phoneNumber, text, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // A gateway problem (no balance, timeout, ...) is something ops must fix, so it is logged as an error;
            // the person on the login page gets a clear message instead of "something went wrong".
            _logger.LogError(exception, "Login code SMS could not be sent");
            throw new ServiceUnavailableException("otp.sms_failed", "We couldn't send the SMS right now. Please try again in a minute.");
        }
    }
}
