using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Features.Rooms;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Buccanet.Windows.Features.Composer;

/// <summary>
/// The field at the bottom of a room. Each room keeps its own draft, caret and reply; the send button never waits on
/// the network, rapid sends keep their order, and only blank text is refused.
/// </summary>
public sealed partial class ComposerView : UserControl
{
    private ShellContext? _context;
    private IComposerHost? _host;
    private RoomInfo? _room;
    private bool _composing;
    private bool _restoring;
    private Task _sending = Task.CompletedTask;

    public ComposerView() => InitializeComponent();

    private Session Session => _context!.Session;

    public void Attach(ShellContext context, IComposerHost host)
    {
        _context = context;
        _host = host;
        AttachDrafts();
        AttachMedia();
    }

    /// <summary>Shows a room's own draft, caret and reply, and whether the person may write there.</summary>
    public void Open(RoomInfo room)
    {
        _room = room;
        _restoring = true;
        var draft = DraftOf(room);
        // What the core kept, as a reply after a restart or a private reply, is the draft from here on.
        _drafts[room.RoomId] = draft;
        Input.Text = draft.Text;
        var start = Math.Min(draft.SelectionStart, draft.Text.Length);
        Input.Select(start, Math.Min(draft.SelectionLength, draft.Text.Length - start));
        _restoring = false;
        ShowBanner(draft);
        HideMentions();
        RoomChanged(room);
        Input.Focus(FocusState.Programmatic);
        _ = RestoreVoiceDraftAsync(room.RoomId);
    }

    /// <summary>Keeps the room's draft as the person leaves it, so it never follows them into another room.</summary>
    public void Leave(string roomId)
    {
        Remember(roomId);
        FlushDraft(roomId);
        StopTyping(roomId);
        KeepVoiceDraft(roomId);
    }

    public void RoomChanged(RoomInfo room)
    {
        if (room.RoomId != _room?.RoomId) return;
        _room = room;
        var name = RoomNames.Of(room);
        Input.PlaceholderText = Strings.Format(RoomListPreview.IsGroup(room) ? "ComposerPlaceholderGroup" : "ComposerPlaceholderDirect", name);
        var writes = room.MayWrite && !room.PeerLeft;
        InputRow.Visibility = writes ? Visibility.Visible : Visibility.Collapsed;
        ReadOnlyNote.Visibility = room.MayWrite ? Visibility.Collapsed : Visibility.Visible;
        PeerLeftNote.Visibility = room.PeerLeft ? Visibility.Visible : Visibility.Collapsed;
        PeerLeftText.Text = room.PeerLeft ? Strings.Format("PeerLeftNote", name) : "";
        if (!writes) Banner.Visibility = Visibility.Collapsed;
    }

    private void OnInputKey(object sender, KeyRoutedEventArgs e)
    {
        if (MentionKey(e) || BackspaceGrapheme(e)) return;
        if (e.Key == global::Windows.System.VirtualKey.Up && !Modified() && Input.Text.Length == 0 && Draft.Editing is null)
        {
            e.Handled = EditLatestRequested?.Invoke() == true;
            return;
        }
        if (e.Key != global::Windows.System.VirtualKey.Enter) return;
        var shift = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(global::Windows.System.VirtualKey.Shift)
            .HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);
        switch (ComposerRules.OnEnter(shift, _composing))
        {
            case EnterAction.Send:
                e.Handled = true;
                Send();
                break;
            case EnterAction.Ignore:
                break;
        }
    }

    /// <summary>Alt or Ctrl is held: Up then belongs to a shortcut, as Alt and Up for the room above.</summary>
    private static bool Modified()
    {
        static bool Down(global::Windows.System.VirtualKey key) =>
            Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);
        return Down(global::Windows.System.VirtualKey.Menu) || Down(global::Windows.System.VirtualKey.Control);
    }

    /// <summary>The person pressed Up in an empty field, to edit their latest message; true when it started.</summary>
    public event Func<bool>? EditLatestRequested;

    /// <summary>An input method is composing text in the field.</summary>
    public bool IsComposing => _composing;

    private void OnCompositionStarted(TextBox sender, TextCompositionStartedEventArgs args) => _composing = true;

    private void OnCompositionEnded(TextBox sender, TextCompositionEndedEventArgs args) => _composing = false;

    private void OnSend(object sender, RoutedEventArgs e) => Send();

    /// <summary>The other person left this chat: a fresh one with them takes over, and opens.</summary>
    private void OnNewChat(object sender, RoutedEventArgs e)
    {
        if (_room?.Peer is not { } person) return;
        _context!.Try(async () =>
        {
            var fresh = await Session.Client.OpenDirect(person);
            await Session.RefreshRoomsAsync();
            _host?.OpenRoom(fresh.RoomId);
        });
    }

    /// <summary>Sends as written: the field clears at once and the message shows with its clock before the relay answers.</summary>
    private void Send()
    {
        var text = Input.Text;
        if (_room is not { } room || !ComposerRules.CanSend(text)) return;
        var draft = Draft;
        var preview = PreviewFor(text);
        HidePreview();
        _dismissedUrl = null;
        _restoring = true;
        Input.Text = "";
        _restoring = false;
        Forget(room.RoomId);
        StopTyping(room.RoomId);
        ShowBanner(Draft);
        ShowSendButton();
        _sending = SendAfter(_sending, room.RoomId, text, draft, preview);
    }

    /// <summary>Waits for the previous send to reach the outbox, so rapid sends keep the order they were written in.</summary>
    private async Task SendAfter(Task previous, string roomId, string text, DraftState draft, LinkPreview? preview)
    {
        await previous;
        try
        {
            var client = Session.Client;
            if (draft.Editing is { } edited)
            {
                _host?.Updated(await client.EditMessage(roomId, edited.Id, text));
                return;
            }
            var message = (preview, draft.ReplyId) switch
            {
                ({ } shown, var replyTo) => await client.QueueWithPreview(roomId, text, replyTo, shown),
                (null, { } replyTo) => await client.QueueReply(roomId, text, replyTo),
                _ => await client.QueueText(roomId, text),
            };
            _host?.Queued(message);
        }
        catch (Exception error)
        {
            Restore(roomId, text, draft);
            _context!.ShowNotice(Strings.Failure(error));
        }
    }

    /// <summary>Puts back a text the core did not take, when the person has not started another.</summary>
    private void Restore(string roomId, string text, DraftState draft)
    {
        if (_room?.RoomId == roomId && Input.Text.Length == 0)
        {
            _drafts[roomId] = draft with { Text = text };
            Open(_room);
        }
    }

    public bool Escape()
    {
        if (MentionPanel.Visibility == Visibility.Visible)
        {
            HideMentions();
            return true;
        }
        if (RecordBar.Visibility == Visibility.Visible)
        {
            RecordBar.Cancel();
            return true;
        }
        if (Draft.ReplyTo is null && Draft.Editing is null) return false;
        CancelBanner();
        return true;
    }
}
