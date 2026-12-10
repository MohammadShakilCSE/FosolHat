namespace FosolHat.Application.Money;

/// <summary>The "Payments" section of appsettings.json (the parts Application needs; each provider's own keys are read in Infrastructure).</summary>
public class OnlinePaymentSettings
{
    public const string SectionName = "Payments";

    /// <summary>
    /// The buyer website's address, e.g. "https://fosolhat.com". bKash and Nagad send the buyer back to
    /// {WebsiteUrl}/wallet/top-up?id=... (or /bn/wallet/top-up for Bangla) when they're done.
    /// </summary>
    public string WebsiteUrl { get; set; } = "http://localhost:3000";
}
