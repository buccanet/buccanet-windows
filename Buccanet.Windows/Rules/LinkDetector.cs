using System.Text.RegularExpressions;

namespace Buccanet.Windows.Rules;

public enum LinkKind
{
    Web,
    Email,
    Phone,
}

/// <summary>A link found in a text: where it sits, in UTF-16 units, and what opening it reaches.</summary>
public readonly record struct FoundLink(int Start, int Length, LinkKind Kind, string Target)
{
    public int End => Start + Length;
}

/// <summary>
/// Finds web addresses, emails and phone numbers in a message, leaving out the punctuation that ends a sentence
/// around them, such as a final period or a closing parenthesis the link did not open.
/// </summary>
public static partial class LinkDetector
{
    private const string TrailingPunctuation = ".,;:!?'\"»…";

    [GeneratedRegex(@"\b(?:https?://|www\.)[^\s<>]+", RegexOptions.IgnoreCase)]
    private static partial Regex WebPattern();

    [GeneratedRegex(@"\b[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}\b")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"(?<![\w+])\+?\d[\d ().\-]{5,}\d(?!\w)")]
    private static partial Regex PhonePattern();

    public static IReadOnlyList<FoundLink> Find(string text)
    {
        var found = new List<FoundLink>();
        foreach (Match match in WebPattern().Matches(text)) AddWeb(found, match);
        foreach (Match match in EmailPattern().Matches(text)) AddIfFree(found, new FoundLink(match.Index, match.Length, LinkKind.Email, "mailto:" + match.Value));
        foreach (Match match in PhonePattern().Matches(text)) AddPhone(found, match);
        found.Sort((a, b) => a.Start.CompareTo(b.Start));
        return found;
    }

    private static void AddWeb(List<FoundLink> found, Match match)
    {
        var length = TrimmedLength(match.Value);
        if (length == 0) return;
        var value = match.Value[..length];
        var target = value.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + value : value;
        AddIfFree(found, new FoundLink(match.Index, length, LinkKind.Web, target));
    }

    private static void AddPhone(List<FoundLink> found, Match match)
    {
        var digits = match.Value.Count(char.IsAsciiDigit);
        if (digits < 7 || digits > 15) return;
        var dialled = (match.Value.StartsWith('+') ? "+" : "") + new string(match.Value.Where(char.IsAsciiDigit).ToArray());
        AddIfFree(found, new FoundLink(match.Index, match.Length, LinkKind.Phone, "tel:" + dialled));
    }

    /// <summary>The length of a web address once the sentence's punctuation and unopened brackets are left out.</summary>
    public static int TrimmedLength(string value)
    {
        var end = value.Length;
        while (end > 0)
        {
            var last = value[end - 1];
            if (TrailingPunctuation.Contains(last)) { end--; continue; }
            if (last == ')' && Unbalanced(value[..end], '(', ')')) { end--; continue; }
            if (last == ']' && Unbalanced(value[..end], '[', ']')) { end--; continue; }
            break;
        }
        return end;
    }

    private static bool Unbalanced(string value, char open, char close) => value.Count(c => c == close) > value.Count(c => c == open);

    private static void AddIfFree(List<FoundLink> found, FoundLink link)
    {
        if (found.Any(other => link.Start < other.End && other.Start < link.End)) return;
        found.Add(link);
    }
}
