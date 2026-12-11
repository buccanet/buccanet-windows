namespace Buccanet.Windows.Rules;

[Flags]
public enum TextStyle
{
    None = 0,
    Bold = 1,
    Italic = 2,
    Strike = 4,
    Code = 8,
}

/// <summary>A run of a message as shown: its text, its style, and the link or member it opens.</summary>
public sealed record TextSpan(string Text, TextStyle Style, string? Link = null, string? MentionId = null);

/// <summary>A member a message can name with <c>@</c>.</summary>
public readonly record struct MentionName(string DeviceId, string Name);

/// <summary>
/// Reads a message as every platform does: <c>*bold*</c>, <c>_italic_</c>, <c>~strike~</c> and <c>`code`</c> at word
/// boundaries, links, emails and phone numbers, and mentions of members by name. Markers inside a link or a mention
/// stay as written, and nothing is styled inside code.
/// </summary>
public static class MessageMarkup
{
    /// <summary>The id a mention of everyone carries.</summary>
    public const string Everyone = "@all";

    public static IReadOnlyList<TextSpan> Parse(string text, IReadOnlyList<MentionName> mentions, bool mentionsAll)
    {
        var atoms = Atoms(text, mentions, mentionsAll);
        var chunks = new List<(int Start, int End, TextStyle Style)>();
        new Reader(text, atoms, chunks).Read(0, text.Length, TextStyle.None);
        return Split(text, chunks, atoms);
    }

    private sealed record Atom(int Start, int End, string? Link, string? MentionId);

    private static List<Atom> Atoms(string text, IReadOnlyList<MentionName> mentions, bool mentionsAll)
    {
        var atoms = LinkDetector.Find(text).Select(link => new Atom(link.Start, link.End, link.Target, null)).ToList();
        var names = mentions.Select(m => (m.DeviceId, m.Name)).ToList();
        if (mentionsAll) names.AddRange([(Everyone, "all"), (Everyone, "everyone")]);
        foreach (var (id, name) in names.OrderByDescending(n => n.Name.Length))
        {
            foreach (var start in MentionStarts(text, name))
            {
                var end = start + name.Length + 1;
                if (atoms.Any(a => start < a.End && a.Start < end)) continue;
                atoms.Add(new Atom(start, end, null, id));
            }
        }
        atoms.Sort((a, b) => a.Start.CompareTo(b.Start));
        return atoms;
    }

    private static IEnumerable<int> MentionStarts(string text, string name)
    {
        if (name.Length == 0) yield break;
        var at = 0;
        while ((at = text.IndexOf("@" + name, at, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            var after = at + name.Length + 1;
            var startsWord = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
            var endsWord = after >= text.Length || !char.IsLetterOrDigit(text[after]);
            if (startsWord && endsWord) yield return at;
            at = after;
        }
    }

    private static List<TextSpan> Split(string text, List<(int Start, int End, TextStyle Style)> chunks, List<Atom> atoms)
    {
        var spans = new List<TextSpan>();
        foreach (var (start, end, style) in chunks)
        {
            var at = start;
            foreach (var atom in atoms.Where(a => a.Start < end && start < a.End))
            {
                if (atom.Start > at) spans.Add(new TextSpan(text[at..atom.Start], style));
                var from = Math.Max(at, atom.Start);
                var to = Math.Min(end, atom.End);
                spans.Add(new TextSpan(text[from..to], style, atom.Link, atom.MentionId));
                at = to;
            }
            if (at < end) spans.Add(new TextSpan(text[at..end], style));
        }
        return spans;
    }

    /// <summary>Walks the text once, emitting the visible chunks with their style and dropping the markers.</summary>
    private sealed class Reader(string text, List<Atom> atoms, List<(int Start, int End, TextStyle Style)> chunks)
    {
        public void Read(int start, int end, TextStyle style)
        {
            var plain = start;
            var i = start;
            while (i < end)
            {
                var close = Opens(i, end) ? Closing(text[i], i + 1, end) : -1;
                if (close < 0) { i++; continue; }
                Emit(plain, i, style);
                if (text[i] == '`') Emit(i + 1, close, style | TextStyle.Code);
                else Read(i + 1, close, style | Flag(text[i]));
                i = close + 1;
                plain = i;
            }
            Emit(plain, end, style);
        }

        private void Emit(int start, int end, TextStyle style)
        {
            if (end > start) chunks.Add((start, end, style));
        }

        private bool Opens(int i, int end) =>
            Flag(text[i]) != TextStyle.None && !InAtom(i) && (i == 0 || Boundary(text[i - 1]))
            && i + 1 < end && !char.IsWhiteSpace(text[i + 1]) && text[i + 1] != text[i];

        private int Closing(char marker, int from, int end)
        {
            for (var k = from + 1; k < end; k++)
            {
                if (text[k] == '\n') return -1;
                if (text[k] != marker || InAtom(k) || char.IsWhiteSpace(text[k - 1])) continue;
                if (k + 1 == text.Length || Boundary(text[k + 1])) return k;
            }
            return -1;
        }

        private bool InAtom(int index) => atoms.Any(a => a.Start <= index && index < a.End);
    }

    private static bool Boundary(char c) => char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c);

    private static TextStyle Flag(char marker) => marker switch
    {
        '*' => TextStyle.Bold,
        '_' => TextStyle.Italic,
        '~' => TextStyle.Strike,
        '`' => TextStyle.Code,
        _ => TextStyle.None,
    };
}
