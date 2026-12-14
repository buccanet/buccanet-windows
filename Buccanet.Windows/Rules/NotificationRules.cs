namespace Buccanet.Windows.Rules;

/// <summary>What a room's notification shows: its title, the room's last lines, and whether it offers a reply box.</summary>
public sealed record RoomNotice(string Title, IReadOnlyList<string> Lines, bool Reply);

/// <summary>What a click on a notification asks for: a reply to send in a room, the room to open, or nothing.</summary>
public abstract record NoticeAnswer
{
    public sealed record Reply(string RoomId, string Text) : NoticeAnswer;

    public sealed record Open(string RoomId) : NoticeAnswer;

    public sealed record Nothing : NoticeAnswer;
}

/// <summary>
/// The content of the app's notifications and the meaning of a click on one. A room's notification keeps its last
/// three lines under the room's title, with a reply box; a locked room shows only that a message came, with no reply.
/// </summary>
public static class NotificationRules
{
    public const int LinesKept = 3;
    public const string RoomArgument = "room";
    public const string ActionArgument = "action";
    public const string ReplyAction = "reply";
    public const string ReplyInput = "reply";

    /// <summary>The room's notification after a new line, given the lines it showed before, which it updates.</summary>
    public static RoomNotice ForMessage(string title, string line, List<string> kept, bool locked, string appTitle)
    {
        kept.Add(line);
        if (kept.Count > LinesKept) kept.RemoveAt(0);
        return locked ? new RoomNotice(appTitle, [line], Reply: false) : new RoomNotice(title, [.. kept], Reply: true);
    }

    /// <summary>A click: the reply box's text goes to the room when there is text to send, else the room opens.</summary>
    public static NoticeAnswer Answer(IReadOnlyDictionary<string, string> arguments, IReadOnlyDictionary<string, string> input)
    {
        if (!arguments.TryGetValue(RoomArgument, out var roomId)) return new NoticeAnswer.Nothing();
        var reply = arguments.TryGetValue(ActionArgument, out var action) && action == ReplyAction;
        if (reply && input.TryGetValue(ReplyInput, out var text) && ComposerRules.CanSend(text)) return new NoticeAnswer.Reply(roomId, text);
        return new NoticeAnswer.Open(roomId);
    }
}
