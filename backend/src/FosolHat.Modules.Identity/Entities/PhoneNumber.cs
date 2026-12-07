namespace FosolHat.Modules.Identity.Entities;

/// <summary>
/// Bangladeshi mobile numbers. Users type them in many ways; we always store one format: +8801XXXXXXXXX.
/// </summary>
public static class PhoneNumber
{
    /// <summary>
    /// Accepts "01712345678", "8801712345678", "+880 1712-345678" and similar.
    /// Returns "+8801712345678", or null if the text is not a Bangladeshi mobile number.
    /// </summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Any(char.IsLetter))
        {
            return null;
        }

        var digits = new string(input.Where(char.IsDigit).ToArray());

        // "8801712345678" → "01712345678"
        if (digits.StartsWith("880"))
        {
            digits = digits.Substring(2);
        }

        // Mobile numbers are 01 + operator digit (3 to 9) + 8 digits.
        if (digits.Length != 11 || !digits.StartsWith("01") || digits[2] < '3')
        {
            return null;
        }

        return "+88" + digits;
    }
}
