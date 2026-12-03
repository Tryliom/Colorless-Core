using System.Globalization;
using UnityEngine;

/// <summary>
/// Formats and parses numeric values displayed by the UI builder elements.
/// </summary>
public static class UiValueFormatter
{
    public static string Format(float value, UiValueFormat format)
    {
        var culture = CultureInfo.InvariantCulture;

        switch (format)
        {
            case UiValueFormat.Percent:
                return Mathf.RoundToInt(value * 100f).ToString(culture) + "%";
            case UiValueFormat.Integer:
                return Mathf.RoundToInt(value).ToString(culture);
            case UiValueFormat.OneDecimal:
                return value.ToString("0.0", culture);
            default:
                return value.ToString("0.00", culture);
        }
    }

    /// <summary>
    /// Parses a user input. Accepts "50", "50%", "0,5" or "0.5".
    /// </summary>
    public static bool TryParse(string text, UiValueFormat format, out float value)
    {
        value = 0f;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var cleaned = text.Replace("%", string.Empty).Replace(',', '.').Trim();

        if (!float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return false;
        }

        if (format == UiValueFormat.Percent)
        {
            value /= 100f;
        }

        return true;
    }
}
