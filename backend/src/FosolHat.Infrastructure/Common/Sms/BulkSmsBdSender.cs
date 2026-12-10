using System.Text.Json;
using FosolHat.Application.Notifications.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FosolHat.Infrastructure.Common.Sms;

/// <summary>
/// Sends SMS through BulkSMSBD (https://bulksmsbd.net). Used for notification messages and, through
/// <see cref="SmsOtpSender"/>, for login codes. Registered when Sms:Provider is "BulkSmsBd".
/// </summary>
public class BulkSmsBdSender : ISmsSender
{
    // BulkSMSBD answers 202 when it has accepted the message.
    private const int AcceptedCode = 202;

    // The error codes from BulkSMSBD's documentation that someone has to fix in the account or settings.
    private static readonly Dictionary<int, string> KnownErrors = new()
    {
        [1002] = "sender ID not correct or disabled",
        [1003] = "a required field is missing",
        [1005] = "internal error at the gateway",
        [1006] = "balance validity not available",
        [1007] = "balance insufficient",
        [1011] = "user ID not found",
        [1012] = "masking SMS must be sent in Bengali",
        [1013] = "sender ID has no gateway for this API key",
        [1018] = "the account is disabled",
        [1031] = "the account is not verified",
        [1032] = "this server's IP address is not whitelisted",
    };

    private readonly HttpClient _httpClient;
    private readonly BulkSmsBdSettings _settings;
    private readonly ILogger<BulkSmsBdSender> _logger;

    public BulkSmsBdSender(HttpClient httpClient, IOptions<SmsSettings> settings, ILogger<BulkSmsBdSender> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value.BulkSmsBd;
        _logger = logger;
    }

    public async Task SendAsync(string phoneNumber, string text, CancellationToken cancellationToken)
    {
        // Our numbers are "+8801712345678"; BulkSMSBD wants "8801712345678".
        var number = phoneNumber.TrimStart('+');

        // A form POST keeps the API key out of the URL (URLs end up in proxy and server logs).
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["api_key"] = _settings.ApiKey,
            ["senderid"] = _settings.SenderId,
            ["number"] = number,
            ["message"] = text,
            ["type"] = "text",
        });

        using var response = await _httpClient.PostAsync(_settings.Url, form, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new SmsGatewayException($"BulkSMSBD answered HTTP {(int)response.StatusCode}.");
        }

        var code = ReadResponseCode(body);
        if (code == AcceptedCode)
        {
            // The phone number and the text are left out on purpose: personal data, and login codes.
            _logger.LogInformation("SMS accepted by BulkSMSBD");
            return;
        }

        if (code == null)
        {
            throw new SmsGatewayException("BulkSMSBD answered without a response code.");
        }

        if (KnownErrors.TryGetValue(code.Value, out var meaning))
        {
            throw new SmsGatewayException($"BulkSMSBD refused the SMS: {code} ({meaning}).");
        }

        throw new SmsGatewayException($"BulkSMSBD refused the SMS: {code}.");
    }

    /// <summary>
    /// Reads the code from the answer. The documentation doesn't show the answer's format: it is JSON with
    /// "response_code" today, but a plain number ("202") is accepted too.
    /// </summary>
    private static int? ReadResponseCode(string body)
    {
        var trimmed = body.Trim();
        if (int.TryParse(trimmed, out var plainCode))
        {
            return plainCode;
        }

        try
        {
            using var document = JsonDocument.Parse(trimmed);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!document.RootElement.TryGetProperty("response_code", out var codeElement))
            {
                return null;
            }

            if (codeElement.ValueKind == JsonValueKind.Number && codeElement.TryGetInt32(out var jsonCode))
            {
                return jsonCode;
            }

            if (codeElement.ValueKind == JsonValueKind.String && int.TryParse(codeElement.GetString(), out var textCode))
            {
                return textCode;
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
