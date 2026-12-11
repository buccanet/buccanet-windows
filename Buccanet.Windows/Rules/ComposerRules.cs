namespace Buccanet.Windows.Rules;

public enum EnterAction
{
    Send,
    NewLine,
    Ignore,
}

/// <summary>An <c>@</c> the person is typing: where it starts and the letters after it.</summary>
public readonly record struct MentionQuery(int Start, string Query);

/// <summary>What the composer does with keys and text, apart from the control that shows it.</summary>
public static class ComposerRules
{
    /// <summary>Enter sends, Shift+Enter starts a line, and an input method composing a word keeps the key.</summary>
    public static EnterAction OnEnter(bool shift, bool composing) => composing ? EnterAction.Ignore : shift ? EnterAction.NewLine : EnterAction.Send;

    /// <summary>Only blank text is refused; the rest goes as written, spaces and line breaks included.</summary>
    public static bool CanSend(string text) => !string.IsNullOrWhiteSpace(text);

    /// <summary>The mention being typed before the caret, if the caret follows an <c>@</c> that starts a word.</summary>
    public static MentionQuery? ActiveMention(string text, int caret)
    {
        if (caret < 1 || caret > text.Length) return null;
        for (var i = caret - 1; i >= 0; i--)
        {
            var c = text[i];
            if (c == '@') return i == 0 || char.IsWhiteSpace(text[i - 1]) ? new MentionQuery(i, text[(i + 1)..caret]) : null;
            if (char.IsWhiteSpace(c) || caret - i > 40) return null;
        }
        return null;
    }

    /// <summary>The members whose name has a word starting with the query, those starting the name first.</summary>
    public static List<MentionName> Candidates(IEnumerable<MentionName> members, string query)
    {
        var q = query.Trim();
        return members
            .Where(m => q.Length == 0 || m.Name.Split(' ').Any(word => word.StartsWith(q, StringComparison.CurrentCultureIgnoreCase)))
            .OrderBy(m => m.Name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1)
            .ThenBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>The text once a mention replaces the query being typed, and where the caret goes after it.</summary>
    public static (string Text, int Caret) InsertMention(string text, MentionQuery query, string name)
    {
        var end = query.Start + 1 + query.Query.Length;
        var inserted = "@" + name + " ";
        return (text[..query.Start] + inserted + text[end..], query.Start + inserted.Length);
    }
}
