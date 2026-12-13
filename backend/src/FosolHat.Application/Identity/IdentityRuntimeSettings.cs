using FosolHat.Application.Common.Settings;

namespace FosolHat.Application.Identity;

/// <summary>
/// Identity settings that admins change at runtime through /admin/settings (stored in the database, no restart).
/// Not to be confused with <see cref="IdentitySettings"/>: appsettings.json values that need a restart, such as secrets.
/// </summary>
public static class IdentityRuntimeSettings
{
    public static readonly BooleanSetting OtpEnabled = new(
        "identity.otp.enabled",
        defaultValue: true,
        "Require an SMS code at login, on top of the password. Off = phone number and password are enough. " +
        "Setting a password (sign-up, forgotten password) always needs an SMS code, whatever this says. " +
        "Off only works on servers where Identity:AllowLoginWithoutOtp is true (Development); elsewhere the code is always required.");

    public static readonly IntegerSetting OtpLifetimeMinutes = new(
        "identity.otp.lifetime_minutes",
        defaultValue: 5, minimum: 1, maximum: 30,
        "How many minutes a login code works.");

    public static readonly IntegerSetting OtpResendWaitSeconds = new(
        "identity.otp.resend_wait_seconds",
        defaultValue: 60, minimum: 0, maximum: 3600,
        "Seconds a user must wait before asking for another code.");

    public static readonly IntegerSetting OtpMaxCodesPerHour = new(
        "identity.otp.max_codes_per_hour",
        defaultValue: 5, minimum: 1, maximum: 50,
        "Most codes sent to one phone number per hour. Limits SMS cost and stops someone flooding a phone.");

    public static readonly IntegerSetting OtpMaxCodesPerHourAllNumbers = new(
        "identity.otp.max_codes_per_hour_all_numbers",
        defaultValue: 500, minimum: 10, maximum: 100_000,
        "Most codes sent per hour to all numbers together before \"send me a code\" (sign-up, forgotten password) " +
        "stops for a while. Stops someone running up the SMS bill by asking codes for thousands of numbers. " +
        "Logging in with a password is never stopped by this. Raise it if real users hit it.");

    public static readonly IntegerSetting OtpMaxWrongAttempts = new(
        "identity.otp.max_wrong_attempts",
        defaultValue: 5, minimum: 1, maximum: 10,
        "Wrong guesses allowed per code before it stops working. Keep it low: there are only 1,000,000 possible codes.");

    public static readonly IntegerSetting PasswordMaxWrongAttempts = new(
        "identity.password.max_wrong_attempts",
        defaultValue: 5, minimum: 3, maximum: 20,
        "Wrong passwords in a row before the account is locked for a while.");

    public static readonly IntegerSetting PasswordLockoutMinutes = new(
        "identity.password.lockout_minutes",
        defaultValue: 15, minimum: 1, maximum: 1440,
        "How many minutes an account stays locked after too many wrong passwords. Setting a new password by SMS unlocks it.");

    /// <summary>Every setting above. Application/DependencyInjection.cs registers these so they appear in /admin/settings.</summary>
    public static readonly SettingDefinition[] All =
    [
        OtpEnabled,
        OtpLifetimeMinutes,
        OtpResendWaitSeconds,
        OtpMaxCodesPerHour,
        OtpMaxCodesPerHourAllNumbers,
        OtpMaxWrongAttempts,
        PasswordMaxWrongAttempts,
        PasswordLockoutMinutes,
    ];
}
