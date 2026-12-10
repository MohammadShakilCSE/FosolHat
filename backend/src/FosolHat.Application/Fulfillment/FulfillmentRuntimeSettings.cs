using FosolHat.Application.Common.Settings;

namespace FosolHat.Application.Fulfillment;

/// <summary>Fulfillment settings that admins change at runtime through /admin/settings (no restart).</summary>
public static class FulfillmentRuntimeSettings
{
    public static readonly BooleanSetting ProofPhotoRequired = new(
        "fulfillment.proof_photo_required",
        defaultValue: false,
        "Drivers must take a photo at the door before they can mark a delivery delivered. " +
        "Off = the photo is optional.");

    /// <summary>Every setting above. Application/DependencyInjection.cs registers these so they appear in /admin/settings.</summary>
    public static readonly SettingDefinition[] All =
    [
        ProofPhotoRequired,
    ];
}
