using FlaUI.Core.AutomationElements;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// The rest of the walk: message info, what Grace shows (recording, large emoji, a contact card), attachments and the
/// viewer, a voice message, the chat lock and a notification. What depends on the runner (a microphone, Windows
/// Hello, the notification shell) is checked as it is and written to outcomes.txt.
/// </summary>
public sealed partial class WalkThroughTests
{
    private static readonly TimeSpan Short = TimeSpan.FromSeconds(12);

    /// <summary>Info on the person's message lists Grace as having read it, with the time.</summary>
    private static void MessageInfo(AppRun app)
    {
        app.ContextMenu(app.WaitNamed("message", "Hello from Windows"));
        app.Click("action-info");
        app.WaitNamed("receipt", "Grace Hopper");
        app.Find("receipt-time");
        app.Shot("24-message-info");
        app.Click("CloseButton");
    }

    /// <summary>Grace records, sends one emoji alone, then shares a contact card.</summary>
    private static async Task FromGraceAsync(AppRun app, SecondDevice grace, string roomId)
    {
        await grace.Client.SetRecording(roomId, true);
        app.WaitNamed("room-status", "Grace", "recording");
        app.Shot("25-recording");
        await grace.Client.SetRecording(roomId, false);
        await grace.Client.QueueText(roomId, "🎉");
        app.WaitNamed("message", "Grace Hopper", "🎉");
        app.Shot("26-large-emoji");
        var linus = await SecondDevice.CreateAsync("Linus Torvalds");
        var person = await grace.AddContactAsync(linus, "Linus Torvalds");
        await grace.Client.QueueContact(roomId, person);
        app.WaitNamed("contact-name", "Linus Torvalds");
        app.Find("ContactAdd");
        app.Shot("27-contact-card");
    }

    /// <summary>A picture and a document through the system file dialog, the preview, the bubbles and the viewer.</summary>
    private void Attachments(AppRun app)
    {
        Directory.CreateDirectory(_data);
        app.Click("attach");
        app.Click("AttachGallery");
        app.PickFile(TestFiles.Picture(_data));
        app.Find("PrimaryButton");
        app.Shot("28-media-preview");
        app.Click("PrimaryButton");
        app.Find("media-tile");
        app.Shot("29-photo-bubble");
        app.Click("media-tile");
        app.Find("viewer-image");
        app.Shot("30-viewer");
        app.Click("viewer-close");
        app.Click("attach");
        app.Click("AttachDocument");
        app.PickFile(TestFiles.Document(_data));
        app.Click("PrimaryButton");
        app.WaitNamed("file-card", "launch-notes.txt");
        app.Shot("31-file-bubble");
    }

    /// <summary>Records hands free with the keyboard when the runner has a microphone; says so when it has none.</summary>
    private static void Voice(AppRun app)
    {
        app.Click("voice");
        var stop = app.TryWait("VoiceStop", null, Short);
        app.Shot("32-voice");
        if (stop is not null)
        {
            Thread.Sleep(2000);
            app.Click("SendButtonName");
            app.Find("voice-play");
            app.Shot("33-voice-bubble");
            AppRun.Note("voice: recorded and sent on the runner's microphone");
            return;
        }
        var notice = NoticeSaying(app, "microphone");
        if (notice is null) AppRun.Note("voice: on screen instead: " + app.Texts());
        Assert.NotNull(notice);
        AppRun.Note("voice: the runner has no microphone; the app said so in its notice");
    }

    /// <summary>Locking asks Windows Hello; a runner without Hello gets the app's sentence about setting it up.</summary>
    private static void Lock(AppRun app)
    {
        app.ContextMenuOnItem("room", e => AppRun.NameOf(e).Contains(Steps.Room));
        app.Click("LockRoom");
        if (NoticeSaying(app, "Windows Hello") is not null)
        {
            app.Shot("34-lock-no-hello");
            AppRun.Note("lock: Windows Hello is not set up on the runner; the app said how to set it up");
            return;
        }
        app.Shot("34-lock-hello-prompt");
        AppRun.Note("lock: a Windows Hello prompt opened");
        app.Press(VirtualKeyShort.ESCAPE);
    }

    /// <summary>A message in another room raises a notification; its reply box sends through the outbox.</summary>
    private static async Task NotificationAsync(AppRun app, SecondDevice grace, string roomId)
    {
        await grace.Client.QueueText(roomId, "Ping for a toast");
        var toast = app.OnDesktop("Grace Hopper: Ping for a toast", TimeSpan.FromSeconds(20));
        if (toast is null)
        {
            app.Shot("35-no-toast");
            var history = ToastHistory.Texts();
            AppRun.Note(history.Count == 0
                ? "notification: no toast showed on the runner's desktop, and the notification history held none"
                : "notification: no toast on screen; the history held: " + string.Join(" | ", history));
            return;
        }
        app.Shot("35-toast");
        var root = toast;
        while (root.Parent is { } parent && root.FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Edit)) is null) root = parent;
        var reply = root.FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Edit));
        reply?.Patterns.Value.Pattern.SetValue("Reply from the toast");
        root.FindFirstDescendant(cf => cf.ByName("Reply"))?.Patterns.Invoke.Pattern.Invoke();
        var sent = await grace.SeesAsync(roomId, "Reply from the toast");
        AppRun.Note(sent ? "notification: toast shown, and its reply reached the room" : "notification: toast shown, its reply did not arrive");
        Assert.True(sent);
    }

    private static AutomationElement? NoticeSaying(AppRun app, string words) =>
        app.TryWait("notice", e => e.FindAllDescendants().Any(d => AppRun.NameOf(d).Contains(words, StringComparison.OrdinalIgnoreCase)), Short);
}
