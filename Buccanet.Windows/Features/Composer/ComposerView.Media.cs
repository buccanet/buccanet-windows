using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Contacts;
using Buccanet.Windows.Features.Gatherings;
using Buccanet.Windows.Features.Media;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Buccanet.Windows.Features.Composer;

/// <summary>
/// Attachments from the composer: the gallery, the camera, documents, a poll or an event, a paste, and voice
/// messages held on the microphone. Pictures and videos are prepared off the main thread, then queued at once.
/// </summary>
public sealed partial class ComposerView
{
    private void AttachMedia()
    {
        AttachMenu.Items.Add(Entry("AttachGallery", Glyphs.Photo, async () => await SendFilesAsync(await MediaPicker.GalleryAsync(_context!))));
        AttachMenu.Items.Add(Entry("AttachCamera", Glyphs.Camera, async () =>
        {
            if (await MediaPicker.CameraAsync(_context!) is { } shot) await SendFilesAsync([shot]);
        }));
        AttachMenu.Items.Add(Entry("AttachDocument", Glyphs.Document, async () => await SendFilesAsync(await MediaPicker.DocumentsAsync(_context!))));
        AttachMenu.Items.Add(Entry("AttachContact", Glyphs.People, async () =>
        {
            if (await ContactPicker.ChooseOneAsync(_context!.Session, XamlRoot) is { } person) Queue(await Session.Client.QueueContact(_room!.RoomId, person));
        }));
        AttachMenu.Items.Add(new MenuFlyoutSeparator());
        AttachMenu.Items.Add(Entry("AttachPoll", Glyphs.Poll, async () => await PollComposer.ShowAsync(_context!, XamlRoot, _room!, Queue)));
        AttachMenu.Items.Add(Entry("AttachEvent", Glyphs.Calendar, async () => await EventComposer.ShowAsync(_context!, XamlRoot, _room!, null, Queue)));
        VoiceButton.HoldStarted += async () => await RecordBar.StartAsync(locked: false);
        VoiceButton.HoldMoved += (dx, dy) => RecordBar.Slide(dx, dy);
        VoiceButton.HoldEnded += async () => await RecordBar.ReleaseAsync();
        VoiceButton.HandsFree += async () => await RecordBar.StartAsync(locked: true);
        RecordBar.Send += draft => _ = SendDraftsAsync([draft], "");
        RecordBar.Failed += text => _context!.ShowNotice(text);
        RecordBar.RecordingChanged += active => _ = SignalRecordingAsync(active);
        RecordBar.Closed += () => InputRow.Visibility = _room?.MayWrite == false ? Visibility.Collapsed : Visibility.Visible;
        RecordBar.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) =>
        {
            if (RecordBar.Visibility == Visibility.Visible) InputRow.Visibility = Visibility.Collapsed;
        });
    }

    /// <summary>Tells the room the person records a voice message, shown apart from typing; a courtesy signal.</summary>
    private async Task SignalRecordingAsync(bool active)
    {
        if (_room is not { } room) return;
        try
        {
            await Session.Client.SetRecording(room.RoomId, active);
        }
        catch (Exception)
        {
            // Offline, nobody waits for the signal.
        }
    }

    private MenuFlyoutItem Entry(string key, string glyph, Func<Task> action)
    {
        var item = new MenuFlyoutItem { Text = Strings.Get(key), Icon = new FontIcon { Glyph = glyph } };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(item, key);
        item.Click += async (_, _) =>
        {
            if (_room is null) return;
            try
            {
                await action();
            }
            catch (Exception error)
            {
                _context!.ShowNotice(Strings.Failure(error));
            }
        };
        return item;
    }

    private void Queue(ChatMessage message) => _host?.Queued(message);

    /// <summary>A pasted picture or file opens the preview; a pasted text goes in the field as usual.</summary>
    private async void OnPaste(object sender, TextControlPasteEventArgs e)
    {
        var data = Clipboard.GetContent();
        if (data.Contains(StandardDataFormats.Text) || !MediaPicker.CarriesFiles(data)) return;
        e.Handled = true;
        await SendFilesAsync(await MediaPicker.FromDataAsync(data));
    }

    /// <summary>Files dropped on the conversation.</summary>
    public async Task SendDroppedAsync(DataPackageView data) => await SendFilesAsync(await MediaPicker.FromDataAsync(data));

    private async Task SendFilesAsync(IReadOnlyList<StorageFile> files)
    {
        if (files.Count == 0 || _room is null) return;
        if (await MediaPreviewDialog.ShowAsync(XamlRoot, files) is not { } chosen) return;
        var captions = chosen.Items.Count(item => item.Caption.Trim().Length > 0);
        try
        {
            if (captions > 1)
            {
                foreach (var item in chosen.Items) await SendDraftsAsync([await MediaPreparation.PrepareAsync(item.File, item.Edits)], item.Caption);
                return;
            }
            var drafts = new List<AttachmentDraft>();
            foreach (var item in chosen.Items) drafts.Add(await MediaPreparation.PrepareAsync(item.File, item.Edits));
            await SendDraftsAsync(drafts, chosen.Items.FirstOrDefault(item => item.Caption.Trim().Length > 0)?.Caption ?? "");
        }
        catch (MediaTooLargeException tooLarge)
        {
            _context!.ShowNotice(Strings.Format("MediaTooLarge", tooLarge.Message));
        }
    }

    /// <summary>Queues prepared attachments in one message with a caption, as a reply when the person was replying.</summary>
    private async Task SendDraftsAsync(IReadOnlyList<AttachmentDraft> drafts, string caption)
    {
        if (_room is not { } room) return;
        var replyTo = Draft.ReplyTo?.Id;
        try
        {
            var message = await Session.Client.QueueMedia(room.RoomId, caption, drafts.ToArray(), replyTo);
            if (replyTo is not null) _drafts[room.RoomId] = Draft with { ReplyTo = null };
            ShowBanner(Draft);
            _host?.Queued(message);
        }
        catch (Exception error)
        {
            _context!.ShowNotice(Strings.Failure(error));
        }
    }
}
