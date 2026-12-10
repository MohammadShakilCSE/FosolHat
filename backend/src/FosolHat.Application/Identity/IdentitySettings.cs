namespace FosolHat.Application.Identity;

/// <summary>The "Identity" section of appsettings.json.</summary>
public class IdentitySettings
{
    public const string SectionName = "Identity";

    public JwtSettings Jwt { get; set; } = new();

    /// <summary>
    /// Development only: write SMS codes to the log instead of sending them.
    /// Production must leave this false and configure an SMS gateway (the "Sms" section), or the API will not start.
    /// </summary>
    public bool LogOtpCodesInsteadOfSending { get; set; }

    /// <summary>
    /// Safety lock for the "identity.otp.enabled" runtime setting. When false (the default, and production),
    /// the SMS code is always required, even if an admin switches OTP off in /admin/settings.
    /// One wrong click in the admin app must not let anyone log in as anyone.
    /// </summary>
    public bool AllowLoginWithoutOtp { get; set; }

    /// <summary>
    /// Phone numbers that become Admin on their FIRST login (any format, e.g. "01700000000").
    /// This is how the very first admin is created; later admins are promoted through /admin/users.
    /// </summary>
    public List<string> AdminPhoneNumbers { get; set; } = [];
}

/// <summary>How access tokens are signed and how long tokens live.</summary>
public class JwtSettings
{
    public string Issuer { get; set; } = "fosolhat-api";
    public string Audience { get; set; } = "fosolhat-apps";

    /// <summary>Secret for signing access tokens, at least 32 characters. Never commit the production value.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
}
