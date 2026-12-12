using System.Globalization;

namespace Buccanet.Windows.Rules;

/// <summary>Text as the person sees it: flags, families and skin tones count and delete as one character.</summary>
public static class Graphemes
{
    /// <summary>Where the grapheme ending at <paramref name="caret"/> starts, so Backspace removes it whole.</summary>
    public static int PreviousBoundary(string text, int caret)
    {
        if (caret <= 0) return 0;
        var boundary = 0;
        var at = 0;
        while (at < caret)
        {
            boundary = at;
            at += StringInfo.GetNextTextElementLength(text, at);
        }
        return boundary;
    }

    public static int Count(string text) => new StringInfo(text).LengthInTextElements;
}
