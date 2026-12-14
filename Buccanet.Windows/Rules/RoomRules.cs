using System.Globalization;
using System.Text;
using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

/// <summary>Choices and checks behind rooms, polls, pins, safety numbers and copied selections.</summary>
public static class RoomRules
{
    /// <summary>Disappearing message times an admin chooses from: off, 24 hours, 7 days, 90 days.</summary>
    public static readonly uint[] DisappearingChoices = [0, 86_400, 7 * 86_400, 90 * 86_400];

    /// <summary>How long a pin lasts: 24 hours, 7 days, 30 days.</summary>
    public static readonly TimeSpan[] PinChoices = [TimeSpan.FromHours(24), TimeSpan.FromDays(7), TimeSpan.FromDays(30)];

    public const int PollMinOptions = 2;
    public const int PollMaxOptions = 12;

    /// <summary>The quick reactions, the first of which a double click sends.</summary>
    /// <summary>
    /// A room whose only member is this device: leaving it closes it, as the core does for a single member. Another
    /// device of the same person keeps the room open, so the room is not alone then.
    /// </summary>
    public static bool Alone(RoomInfo room) => room.Members.Length <= 1;

    public static readonly string[] QuickReactions = ["👍", "❤️", "😂", "😮", "😢", "🙏"];

    /// <summary>The options a poll sends: trimmed, blank ones left out, duplicates once.</summary>
    public static List<string> PollOptions(IEnumerable<string> written) =>
        written.Select(o => o.Trim()).Where(o => o.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();

    public static bool PollReady(string question, IEnumerable<string> written)
    {
        var count = PollOptions(written).Count;
        return question.Trim().Length > 0 && count >= PollMinOptions && count <= PollMaxOptions;
    }

    /// <summary>A poll takes no more answers once closed or past its deadline.</summary>
    public static bool PollClosed(PollView poll, ulong nowMs) => poll.Closed || poll.ClosesAtMs is { } deadline && deadline <= nowMs;

    /// <summary>The share of voters behind one option, between 0 and 1.</summary>
    public static double PollShare(uint votes, uint voters) => voters == 0 ? 0 : Math.Clamp((double)votes / voters, 0, 1);

    /// <summary>The members who can take over as admin, the people first, then agents, each by name.</summary>
    public static List<MemberInfo> Successors(RoomInfo room) =>
        room.Members.Where(member => !member.Own).OrderBy(member => member.Kind).ThenBy(member => member.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>A 60 digit safety number as 12 groups of 5, four groups to a line.</summary>
    public static string SafetyGroups(string number)
    {
        var digits = new string(number.Where(char.IsAsciiDigit).ToArray());
        var groups = Enumerable.Range(0, (digits.Length + 4) / 5).Select(i => digits.Substring(i * 5, Math.Min(5, digits.Length - i * 5))).ToList();
        return string.Join('\n', groups.Chunk(4).Select(line => string.Join(' ', line)));
    }

    /// <summary>Messages copied together: oldest first, each as "[time] author: text", plain text.</summary>
    public static string CopiedText(IEnumerable<ChatMessage> messages, CultureInfo culture, string you)
    {
        var builder = new StringBuilder();
        foreach (var message in messages.OrderBy(m => m.Seq == 0 ? ulong.MaxValue : m.Seq))
        {
            var at = TimeLabels.Local(message.At);
            var stamp = at is { } moment ? $"[{moment.ToString("g", culture)}] " : "";
            if (builder.Length > 0) builder.Append('\n');
            builder.Append(stamp).Append(message.Own ? you : message.AuthorName).Append(": ").Append(message.Text);
        }
        return builder.ToString();
    }

    /// <summary>The runs of a search hit's text, each marked as matching or not, from UTF-16 ranges.</summary>
    public static List<(string Text, bool Match)> Highlight(string text, IEnumerable<TextRange> ranges)
    {
        var runs = new List<(string, bool)>();
        var at = 0;
        foreach (var range in ranges.OrderBy(r => r.Start))
        {
            var start = (int)Math.Clamp(range.Start, (uint)at, (uint)text.Length);
            var end = (int)Math.Clamp(range.End, (uint)start, (uint)text.Length);
            if (start > at) runs.Add((text[at..start], false));
            if (end > start) runs.Add((text[start..end], true));
            at = end;
        }
        if (at < text.Length) runs.Add((text[at..], false));
        return runs;
    }

    /// <summary>A notification group for a room: Windows takes 64 characters at most, so longer ids are hashed.</summary>
    public static string NotificationGroup(string roomId)
    {
        if (roomId.Length <= 64) return roomId;
        var hash = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(roomId));
        return Convert.ToHexString(hash)[..32];
    }
}
