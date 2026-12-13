using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Features.Rooms;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Dispatching;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace Buccanet.Windows.Features.Notifications;

/// <summary>
/// Windows notifications: one per room, replaced as messages arrive, with the sender and text when the core says
/// the message notifies and a box to reply from the notification. Reading the room on any device clears it, and a
/// locked room's notification says only "New message".
/// </summary>
public static class Toasts
{
    private const int LinesKept = 3;
    private const string RoomArgument = "room";
    private const string ActionArgument = "action";
    private const string ReplyInput = "reply";
    private static readonly Dictionary<string, List<string>> Lines = new();
    private static ShellContext? _context;
    private static DispatcherQueue? _ui;
    private static Func<string, bool>? _inView;
    private static Action<string>? _open;
    private static AppNotificationActivatedEventArgs? _waiting;

    /// <summary>Registers the app for notifications; call once at startup, before the window shows.</summary>
    public static void Register()
    {
        AppNotificationManager.Default.NotificationInvoked += (_, args) => Invoked(args);
        AppNotificationManager.Default.Register();
    }

    /// <summary>A notification that launched the app, handled once the device is open.</summary>
    public static void Launched(AppNotificationActivatedEventArgs args) => _waiting = args;

    public static void Attach(ShellContext context, DispatcherQueue ui, Func<string, bool> inView, Action<string> open)
    {
        _context = context;
        _ui = ui;
        _inView = inView;
        _open = open;
        context.Session.Received += OnReceived;
        if (_waiting is { } waiting)
        {
            _waiting = null;
            Handle(waiting);
        }
    }

    private static async void OnReceived(ClientEvent clientEvent)
    {
        switch (clientEvent)
        {
            case ClientEvent.Message { MessageValue: var message } when !message.Own && message.System is null:
                if (_inView?.Invoke(message.RoomId) == true || _context is null) return;
                if (await _context.Session.Client.Notifies(message)) Show(() => ShowMessage(message));
                break;
            case ClientEvent.RoomUpdated { Room: var room } when room.Unread == 0 && !room.MarkedUnread:
                Clear(room.RoomId);
                break;
            case ClientEvent.ReactionReceived reaction when _inView?.Invoke(reaction.RoomId) != true:
                Show(() => ShowReaction(reaction));
                break;
        }
    }

    /// <summary>Shows a notification; one Windows refuses is written to the error log, and the app carries on.</summary>
    private static void Show(Action show)
    {
        try
        {
            show();
        }
        catch (Exception error)
        {
            ErrorLog.Write(error);
        }
    }

    private static void ShowMessage(ChatMessage message)
    {
        var room = _context!.Session.Rooms.Find(message.RoomId);
        var title = room is null ? message.AuthorName : RoomNames.Of(room);
        var locked = room?.Locked == true;
        var line = locked ? Strings.Get("NotificationLocked") : $"{message.AuthorName}: {Body(message, _context.Session.DeviceId)}";
        var lines = Lines.TryGetValue(message.RoomId, out var kept) ? kept : Lines[message.RoomId] = new();
        lines.Add(line);
        if (lines.Count > LinesKept) lines.RemoveAt(0);
        var builder = new AppNotificationBuilder()
            .AddArgument(RoomArgument, message.RoomId)
            .SetGroup(RoomRules.NotificationGroup(message.RoomId))
            .SetTag(RoomRules.NotificationGroup(message.RoomId))
            .AddText(locked ? Strings.Get("AppTitle") : title);
        foreach (var text in locked ? [line] : lines) builder.AddText(text);
        if (!locked)
        {
            builder.AddTextBox(ReplyInput, Strings.Get("NotificationReplyPlaceholder"), "");
            builder.AddButton(new AppNotificationButton(Strings.Get("NotificationReply"))
                .AddArgument(ActionArgument, "reply")
                .AddArgument(RoomArgument, message.RoomId)
                .SetInputId(ReplyInput));
        }
        AppNotificationManager.Default.Show(builder.BuildNotification());
    }

    private static string Body(ChatMessage message, string ownDeviceId)
    {
        var preview = RoomListPreview.Kind(message);
        if (message.Text.Trim().Length > 0) return RoomListPreview.OneLine(message.Text);
        return Rooms.PreviewTexts.Line(new Preview(preview, false, "", ""), message, ownDeviceId);
    }

    /// <summary>Someone reacted to a message of the person.</summary>
    private static void ShowReaction(ClientEvent.ReactionReceived reaction)
    {
        var room = _context?.Session.Rooms.Find(reaction.RoomId);
        var locked = room?.Locked == true;
        var text = locked ? Strings.Get("NotificationLocked") : Strings.Format("NotificationReaction", reaction.Name, reaction.Emoji, RoomListPreview.OneLine(reaction.Excerpt));
        var builder = new AppNotificationBuilder()
            .AddArgument(RoomArgument, reaction.RoomId)
            .SetGroup(RoomRules.NotificationGroup(reaction.RoomId))
            .AddText(room is null || locked ? Strings.Get("AppTitle") : RoomNames.Of(room))
            .AddText(text);
        AppNotificationManager.Default.Show(builder.BuildNotification());
    }

    /// <summary>A local reminder before an event, which opens its room.</summary>
    public static void Reminder(string roomId, string title, string when)
    {
        var builder = new AppNotificationBuilder()
            .AddArgument(RoomArgument, roomId)
            .AddText(Strings.Format("EventReminder", title))
            .AddText(when);
        AppNotificationManager.Default.Show(builder.BuildNotification());
    }

    public static void Clear(string roomId)
    {
        Lines.Remove(roomId);
        _ = AppNotificationManager.Default.RemoveByGroupAsync(RoomRules.NotificationGroup(roomId));
    }

    private static void Invoked(AppNotificationActivatedEventArgs args) => _ui?.TryEnqueue(() => Handle(args));

    /// <summary>A reply typed in the notification goes through the outbox; a click opens the room.</summary>
    private static void Handle(AppNotificationActivatedEventArgs args)
    {
        if (!args.Arguments.TryGetValue(RoomArgument, out var roomId) || _context is null) return;
        var reply = args.Arguments.TryGetValue(ActionArgument, out var action) && action == "reply";
        if (reply && args.UserInput.TryGetValue(ReplyInput, out var text) && ComposerRules.CanSend(text))
        {
            _context.Try(async () => await _context.Session.Client.QueueText(roomId, text));
            Lines.Remove(roomId);
            return;
        }
        _open?.Invoke(roomId);
    }
}
