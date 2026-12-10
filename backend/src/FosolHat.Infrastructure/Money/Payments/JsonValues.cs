using System.Globalization;
using System.Text.Json;

namespace FosolHat.Infrastructure.Money.Payments;

/// <summary>Reads values from provider answers, which send numbers sometimes as text ("100.00") and sometimes as numbers.</summary>
internal static class JsonValues
{
    public static string? GetString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
    }

    public static decimal? GetDecimal(JsonElement element, string name)
    {
        var text = GetString(element, name);
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
        {
            return amount;
        }

        return null;
    }

    /// <summary>Taka with two decimals and a dot, as providers expect: "1250.00".</summary>
    public static string Amount(decimal amount)
    {
        return amount.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
