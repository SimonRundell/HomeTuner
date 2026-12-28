using System.Globalization;

namespace HomeTuner.Core.Models;

/// <summary>Country codes and names.</summary>
public static class Countries
{
    /// <summary>Upper case two letter code, with UK written as GB. Anything else gives an empty string.</summary>
    public static string Code(string value)
    {
        value = value.Trim().ToUpperInvariant();
        if (value.Length != 2 || !value.All(char.IsAsciiLetterUpper)) return "";
        return value == "UK" ? "GB" : value;
    }

    /// <summary>English name of a country, or the code itself if Windows does not know it.</summary>
    public static string Name(string code)
    {
        if (code.Length == 0) return "";
        try
        {
            return new RegionInfo(code).EnglishName;
        }
        catch (ArgumentException)
        {
            return code;
        }
    }
}
