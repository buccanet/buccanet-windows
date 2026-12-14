using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Microsoft.UI.Xaml;

namespace Buccanet.Windows.Features.Composer;

/// <summary>
/// Voice messages held on the microphone or recorded hands free. A recording or its preview stays as the room's voice
/// draft, on disk, when the person leaves the room or closes the app, until it is sent or deleted.
/// </summary>
public sealed partial class ComposerView
{
    private Task _keeping = Task.CompletedTask;
    private string? _recordingIn;

    private void AttachVoice()
    {
        VoiceButton.HoldStarted += async () => await RecordBar.StartAsync(locked: false);
        VoiceButton.HoldMoved += (dx, dy) => RecordBar.Slide(dx, dy);
        VoiceButton.HoldEnded += async () => await RecordBar.ReleaseAsync();
        VoiceButton.HoldTakenAway += RecordBar.Lock;
        VoiceButton.HandsFree += async () => await RecordBar.StartAsync(locked: true);
        RecordBar.Send += SendVoice;
        RecordBar.Previewed += draft => SaveVoiceDraft(_room?.RoomId, draft);
        RecordBar.Discarded += () => DeleteVoiceDraft(_room?.RoomId);
        RecordBar.Failed += text => _context!.ShowNotice(text);
        RecordBar.RecordingChanged += active => _ = SignalRecordingAsync(active);
        RecordBar.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => ShowFieldBesideRecording());
    }

    /// <summary>
    /// While a voice message is being made, the bar stands where the field, the emoji and the attachments were, and the
    /// microphone stays: hiding it would end the hold of the finger on it.
    /// </summary>
    private void ShowFieldBesideRecording()
    {
        var field = RecordBar.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        EmojiButton.Visibility = field;
        AttachButton.Visibility = field;
        Input.Visibility = field;
    }

    private void SendVoice(AttachmentDraft draft)
    {
        DeleteVoiceDraft(_room?.RoomId);
        _ = SendDraftsAsync([draft], "");
    }

    /// <summary>Stops a recording or takes its preview as the person leaves the room, and keeps it for that room.</summary>
    private void KeepVoiceDraft(string roomId)
    {
        _keeping = KeepVoiceDraftAsync(roomId);
    }

    private async Task KeepVoiceDraftAsync(string roomId)
    {
        if (await RecordBar.KeepAsync() is { } draft) SaveVoiceDraft(roomId, draft);
    }

    /// <summary>Shows the room's voice draft once the one being kept from the previous room is on disk.</summary>
    private async Task RestoreVoiceDraftAsync(string roomId)
    {
        await _keeping;
        if (_room?.RoomId != roomId || RecordBar.Active) return;
        if (Session.VoiceDrafts.Load(roomId) is not { } kept) return;
        await RecordBar.ShowDraftAsync(new AttachmentDraft(AttachmentKind.Voice, kept.Mime, "voice.m4a", kept.Audio, null, null, kept.DurationMs, kept.Waveform, []));
    }

    private void SaveVoiceDraft(string? roomId, AttachmentDraft draft)
    {
        if (roomId is null) return;
        Session.VoiceDrafts.Save(new VoiceDraft(roomId, draft.Bytes, draft.Mime, draft.DurationMs ?? 0, draft.Waveform));
    }

    private void DeleteVoiceDraft(string? roomId)
    {
        if (roomId is not null) Session.VoiceDrafts.Delete(roomId);
    }

    /// <summary>
    /// Tells the room the person records a voice message, shown apart from typing; a courtesy signal. The end goes to
    /// the room the recording started in, which the person may have left by then.
    /// </summary>
    private async Task SignalRecordingAsync(bool active)
    {
        var roomId = active ? _room?.RoomId : _recordingIn;
        _recordingIn = active ? roomId : null;
        if (roomId is null) return;
        try
        {
            await Session.Client.SetRecording(roomId, active);
        }
        catch (Exception)
        {
            // Offline, nobody waits for the signal.
        }
    }
}
