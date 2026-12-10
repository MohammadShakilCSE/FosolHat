namespace FosolHat.Infrastructure.Common.Sms;

/// <summary>The "Sms" section of appsettings.json: which SMS gateway sends login codes and notification messages.</summary>
public class SmsSettings
{
    public const string SectionName = "Sms";

    /// <summary>
    /// "Log" (the default): nothing is sent, messages are written to the log. Use it on laptops and test servers.
    /// "BulkSmsBd": send through BulkSMSBD (bulksmsbd.net); fill in <see cref="BulkSmsBd"/>.
    /// </summary>
    public string Provider { get; set; } = SmsProviders.Log;

    public BulkSmsBdSettings BulkSmsBd { get; set; } = new();
}

/// <summary>The values allowed in Sms:Provider.</summary>
public static class SmsProviders
{
    public const string Log = "Log";
    public const string BulkSmsBd = "BulkSmsBd";
}

/// <summary>The account at BulkSMSBD. Never commit the API key: set it with the environment variable Sms__BulkSmsBd__ApiKey.</summary>
public class BulkSmsBdSettings
{
    /// <summary>The single-SMS endpoint.</summary>
    public string Url { get; set; } = "https://bulksmsbd.net/api/smsapi";

    /// <summary>The API key from the BulkSMSBD dashboard.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>The sender ID BulkSMSBD approved for the account (a number, or a name for masking SMS).</summary>
    public string SenderId { get; set; } = string.Empty;

    /// <summary>How long to wait for the gateway before giving up (the outbox retries later).</summary>
    public int TimeoutSeconds { get; set; } = 15;
}
