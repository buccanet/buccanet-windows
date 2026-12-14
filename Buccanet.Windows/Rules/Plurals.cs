using System.Globalization;

namespace Buccanet.Windows.Rules;

/// <summary>
/// Which form a count takes in a language: English takes the singular for 1 only, French for 0 and 1. A counted string
/// has a pair of keys, its stem with One and with Many.
/// </summary>
public static class Plurals
{
    public static bool IsOne(long count, CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "fr" ? count is 0 or 1 : count == 1;

    public static string Key(string stem, long count, CultureInfo culture) => stem + (IsOne(count, culture) ? "One" : "Many");
}
