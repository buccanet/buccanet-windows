using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

/// <summary>Where a bubble sits in a run of messages by one author, which sets its corners and spacing.</summary>
public enum RunPosition
{
    Single,
    First,
    Middle,
    Last,
}

/// <summary>One row of the conversation, keyed so the list keeps each element across updates.</summary>
public abstract record TimelineRow(string Key);

public sealed record DayRow(DateTime Day) : TimelineRow("day:" + Day.ToString("yyyy-MM-dd"));

public sealed record UnreadRow(int Count) : TimelineRow(UnreadKey)
{
    public const string UnreadKey = "unread";
}

public sealed record SystemRow(ChatMessage Message) : TimelineRow(Message.Id);

public sealed record MessageRow(ChatMessage Message, RunPosition Position, bool ShowAuthor) : TimelineRow(Message.Id);

/// <summary>
/// Lays out a room's messages, oldest first, as rows: a separator for each day, one where unread messages start,
/// and runs of one author's messages that show the name once.
/// </summary>
public static class TimelineRows
{
    /// <summary>Messages of one author further apart than this start a new run.</summary>
    public static readonly TimeSpan RunGap = TimeSpan.FromMinutes(10);

    /// <param name="unreadAfterSeq">Messages of others after this seq are unread; null shows no separator.</param>
    /// <param name="group">Whether the room has more than two members, so names show on bubbles of others.</param>
    public static List<TimelineRow> Build(IReadOnlyList<ChatMessage> messages, ulong? unreadAfterSeq, bool group)
    {
        var rows = new List<TimelineRow>();
        var unreadStart = UnreadStart(messages, unreadAfterSeq);
        DateTime? day = null;
        for (var i = 0; i < messages.Count; i++)
        {
            var message = messages[i];
            var local = TimeLabels.Local(message.At);
            if (local is { } moment && moment.Date != day)
            {
                day = moment.Date;
                rows.Add(new DayRow(moment.Date));
            }
            if (i == unreadStart) rows.Add(new UnreadRow(UnreadCount(messages, i)));
            if (message.System is not null) { rows.Add(new SystemRow(message)); continue; }
            var joinsPrevious = i != unreadStart && Joins(messages, i - 1, i);
            var joinsNext = i + 1 != unreadStart && Joins(messages, i, i + 1);
            rows.Add(new MessageRow(message, Position(joinsPrevious, joinsNext), group && !message.Own && !joinsPrevious));
        }
        return rows;
    }

    private static int UnreadStart(IReadOnlyList<ChatMessage> messages, ulong? after)
    {
        if (after is not { } seq) return -1;
        for (var i = 0; i < messages.Count; i++)
        {
            var message = messages[i];
            if (message.Seq > seq && !message.Own && message.System is null) return i;
        }
        return -1;
    }

    private static int UnreadCount(IReadOnlyList<ChatMessage> messages, int from) =>
        messages.Skip(from).Count(message => !message.Own && message.System is null);

    /// <summary>Whether two neighbouring messages belong to one run: same author, same day, close in time.</summary>
    public static bool Joins(IReadOnlyList<ChatMessage> messages, int earlier, int later)
    {
        if (earlier < 0 || later >= messages.Count) return false;
        var a = messages[earlier];
        var b = messages[later];
        if (a.System is not null || b.System is not null) return false;
        if (a.Own != b.Own || (!a.Own && a.SenderDeviceId != b.SenderDeviceId)) return false;
        if (TimeLabels.Local(a.At) is not { } first || TimeLabels.Local(b.At) is not { } second) return true;
        return first.Date == second.Date && second - first < RunGap;
    }

    private static RunPosition Position(bool joinsPrevious, bool joinsNext) => (joinsPrevious, joinsNext) switch
    {
        (false, false) => RunPosition.Single,
        (false, true) => RunPosition.First,
        (true, true) => RunPosition.Middle,
        _ => RunPosition.Last,
    };
}
