using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Composer;

/// <summary>
/// What a room's composer holds while the person is elsewhere: the text, the caret, the message it answers, or an edit.
/// The text and the reply are kept by the core with the room, so both come back after a restart.
/// </summary>
public sealed record DraftState(string Text, int SelectionStart, int SelectionLength, Quote? ReplyTo, ChatMessage? Editing)
{
    public static readonly DraftState Empty = new("", 0, 0, null, null);

    /// <summary>
    /// The id of the message the draft answers, when it can still be answered: held here, or in the room a private
    /// reply brought it from.
    /// </summary>
    public string? ReplyId => ReplyTo is { } quote && Quotes.Leads(quote) ? quote.Id : null;
}

/// <summary>Drafts kept per room, handed to the core at a measured pace, and the typing signal while the person writes.</summary>
public sealed partial class ComposerView
{
    private static readonly TimeSpan DraftPace = TimeSpan.FromMilliseconds(400);
    private readonly Dictionary<string, DraftState> _drafts = new();
    private readonly HashSet<string> _typingIn = new();
    private DispatcherQueueTimer? _draftTimer;
    private string? _draftRoom;

    private void AttachDrafts()
    {
        _draftTimer = DispatcherQueue.CreateTimer();
        _draftTimer.Interval = DraftPace;
        _draftTimer.IsRepeating = false;
        _draftTimer.Tick += (_, _) =>
        {
            if (_draftRoom is { } roomId) FlushDraft(roomId);
        };
    }

    private DraftState Draft => _room is null ? DraftState.Empty : _drafts.GetValueOrDefault(_room.RoomId, DraftState.Empty);

    private DraftState DraftOf(RoomInfo room)
    {
        if (_drafts.TryGetValue(room.RoomId, out var kept)) return kept;
        var text = room.Draft ?? "";
        return DraftState.Empty with { Text = text, SelectionStart = text.Length, ReplyTo = room.DraftReply };
    }

    /// <summary>
    /// Forgets what this window kept of a room's draft, so the room opens on the draft the core holds, as a private
    /// reply the core just put there.
    /// </summary>
    public void ForgetKept(string roomId) => _drafts.Remove(roomId);

    private void Remember(string roomId)
    {
        if (_room?.RoomId != roomId) return;
        _drafts[roomId] = Draft with { Text = Input.Text, SelectionStart = Input.SelectionStart, SelectionLength = Input.SelectionLength };
    }

    private void Forget(string roomId)
    {
        _drafts[roomId] = DraftState.Empty;
        _draftTimer?.Stop();
    }

    private void OnInputChanged(object sender, TextChangedEventArgs e)
    {
        if (KeepWithinLimit()) return;
        ShowSendButton();
        if (_restoring || _room is not { } room) return;
        Remember(room.RoomId);
        _draftRoom = room.RoomId;
        _draftTimer?.Stop();
        _draftTimer?.Start();
        Typing(room.RoomId, ComposerRules.CanSend(Input.Text));
        UpdateMentions();
        UpdateLinkPreview();
    }

    private void OnInputSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (_restoring || _room is null) return;
        Remember(_room.RoomId);
        UpdateMentions();
    }

    /// <summary>Hands the draft and the message it answers to the core, line breaks included; a blank text clears it.</summary>
    private void FlushDraft(string roomId)
    {
        var draft = _drafts.GetValueOrDefault(roomId, DraftState.Empty);
        var editing = draft.Editing is not null;
        _ = SaveDraftAsync(roomId, editing ? "" : draft.Text, editing ? null : draft.ReplyTo?.Id);
    }

    private async Task SaveDraftAsync(string roomId, string text, string? replyTo)
    {
        try
        {
            await Session.Client.SetDraft(roomId, text, replyTo);
        }
        catch (Exception)
        {
            // The draft stays in this window and goes with the next change.
        }
    }

    private void Typing(string roomId, bool active)
    {
        if (active == _typingIn.Contains(roomId)) return;
        if (active) _typingIn.Add(roomId);
        else _typingIn.Remove(roomId);
        _ = SignalTypingAsync(roomId, active);
    }

    private void StopTyping(string roomId) => Typing(roomId, false);

    private async Task SignalTypingAsync(string roomId, bool active)
    {
        try
        {
            await Session.Client.SetTyping(roomId, active);
        }
        catch (Exception)
        {
            // Typing is a courtesy signal: offline, nobody is waiting for it.
        }
    }

    /// <summary>The send button shows once there is text to send; the microphone takes its place otherwise.</summary>
    private void ShowSendButton()
    {
        var text = ComposerRules.CanSend(Input.Text) || Draft.Editing is not null;
        SendButton.Visibility = text ? Visibility.Visible : Visibility.Collapsed;
        VoiceButton.Visibility = text ? Visibility.Collapsed : Visibility.Visible;
    }
}
