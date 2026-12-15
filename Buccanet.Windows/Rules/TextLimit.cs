namespace Buccanet.Windows.Rules;

/// <summary>
/// The length a message may have, counted as the core counts it, in characters rather than UTF-16 units: the composer
/// stops there, a paste is cut there, and a quiet count shows over the last stretch before it.
/// </summary>
public static class TextLimit
{
    /// <summary>How close to the limit the count starts to show.</summary>
    public const int CountReach = 500;

    public static int Count(string text) => text.EnumerateRunes().Count();

    /// <summary>The text cut after its first characters up to the given count; the text itself when it fits.</summary>
    public static string Fit(string text, int max)
    {
        if (max <= 0) return "";
        var kept = 0;
        var units = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (kept == max) return text[..units];
            kept++;
            units += rune.Utf16SequenceLength;
        }
        return text;
    }

    /// <summary>What a paste may add: the room left, with the selection it replaces given back.</summary>
    public static int Room(string text, string selected, int max) => Math.Max(0, max - Count(text) + Count(selected));

    public static bool ShowsCount(int count, int max) => count >= max - CountReach;
}
