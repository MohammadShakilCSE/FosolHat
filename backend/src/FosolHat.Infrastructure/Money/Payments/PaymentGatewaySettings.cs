namespace FosolHat.Infrastructure.Money.Payments;

/// <summary>
/// The provider parts of the "Payments" section of appsettings.json. Each provider has a Mode:
/// "Off" (not offered to buyers), "Fake" (development: every payment is approved at once, no money moves)
/// or "Live" (real calls to BaseUrl: the provider's sandbox or production address).
/// Never commit keys or passwords: set them with environment variables, e.g. Payments__Bkash__AppSecret.
/// </summary>
public class PaymentGatewaySettings
{
    public const string SectionName = "Payments";

    public BkashSettings Bkash { get; set; } = new();
    public NagadSettings Nagad { get; set; } = new();
}

/// <summary>The values allowed in Payments:Bkash:Mode and Payments:Nagad:Mode.</summary>
public static class PaymentModes
{
    public const string Off = "Off";
    public const string Fake = "Fake";
    public const string Live = "Live";
}

/// <summary>A bKash tokenized checkout merchant account.</summary>
public class BkashSettings
{
    public string Mode { get; set; } = PaymentModes.Off;

    /// <summary>Sandbox: https://tokenized.sandbox.bka.sh/v1.2.0-beta. Production: https://tokenized.pay.bka.sh/v1.2.0-beta.</summary>
    public string BaseUrl { get; set; } = "https://tokenized.sandbox.bka.sh/v1.2.0-beta";

    public string AppKey { get; set; } = string.Empty;
    public string AppSecret { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>A Nagad online payment merchant account.</summary>
public class NagadSettings
{
    public string Mode { get; set; } = PaymentModes.Off;

    /// <summary>Sandbox: http://sandbox.mynagad.com:10080/remote-payment-gateway-1.0. Production: the address Nagad gives you.</summary>
    public string BaseUrl { get; set; } = "http://sandbox.mynagad.com:10080/remote-payment-gateway-1.0";

    public string MerchantId { get; set; } = string.Empty;

    /// <summary>Optional: the merchant's Nagad account number.</summary>
    public string MerchantNumber { get; set; } = string.Empty;

    /// <summary>Our RSA private key (PKCS#8), base64 or PEM. Nagad has the matching public key.</summary>
    public string MerchantPrivateKey { get; set; } = string.Empty;

    /// <summary>Nagad's RSA public key, base64 or PEM.</summary>
    public string NagadPublicKey { get; set; } = string.Empty;

    /// <summary>This server's public IPv4 address; Nagad asks for it in a header and may whitelist it.</summary>
    public string ServerIp { get; set; } = "127.0.0.1";

    public int TimeoutSeconds { get; set; } = 30;
}
