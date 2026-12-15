using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Texts as written and at the limit, on screen: a text goes with its spaces and lines; the composer counts the last
/// 500 characters before the limit and stops there; a message of a type this version does not know shows its fallback.
/// The notifications the app builds for a message and a reaction in a room out of view, and their removal once read.
/// </summary>
public sealed class TextsAndNoticesTests
{
    private const string Hello = "Hello from Windows";

    [Fact]
    public async Task TextsAndNotifications()
    {
        using var scene = await Scene.StartAsync("tx-");
        var app = scene.App;
        app.Maximize();
        AsWritten(app);
        Limit(app);
        await UnknownTypeAsync(app, scene);
        await NotificationsAsync(app, scene);
    }

    /// <summary>A text with leading spaces and a second line goes exactly as written.</summary>
    private static void AsWritten(AppRun app)
    {
        const string written = "  Two spaces first\rthen a second line";
        app.Type("composer", written);
        app.Press(VirtualKeyShort.ENTER, "composer");
        var bubble = app.WaitNamed("message", "then a second line", "sent");
        var body = bubble.FindAllDescendants().Where(e => e.Patterns.Text.IsSupported)
            .First(e => e.Patterns.Text.Pattern.DocumentRange.GetText(-1).Contains("second line"));
        var shown = body.Patterns.Text.Pattern.DocumentRange.GetText(-1).Replace("\r\n", "\r").Replace('\n', '\r');
        Assert.StartsWith(written, shown);
        app.Shot("01-as-written");
    }

    /// <summary>
    /// Over the last 500 characters of the 16,000 a message may hold, a quiet count shows beside the send button; a
    /// paste that would pass the limit is cut there with a notice, and typing stops there.
    /// </summary>
    private static void Limit(AppRun app)
    {
        app.Type("composer", new string('x', 15_499));
        Assert.Null(app.TryFind("char-count"));
        app.Type("composer", new string('x', 15_600));
        app.WaitNamed("char-count", "15,600 / 16,000");
        app.Shot("02-count");
        SetClipboard(new string('y', 600));
        app.Find("composer").Focus();
        app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.END);
        app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_V);
        app.Find("notice", e => e.FindAllDescendants().Any(d => AppRun.NameOf(d).Contains("Text cut at 16,000 characters")));
        app.WaitNamed("char-count", "16,000 / 16,000");
        Assert.Equal(16_000, app.Value("composer").Length);
        app.TypeHere("zz");
        Thread.Sleep(500);
        Assert.Equal(16_000, app.Value("composer").Length);
        app.Shot("03-cut-at-limit");
        app.Type("composer", "");
        app.Gone("char-count");
    }

    /// <summary>Puts text on the clipboard as another app copying it would.</summary>
    private static void SetClipboard(string text)
    {
        var file = Path.Combine(Path.GetTempPath(), "buccanet-clipboard.txt");
        File.WriteAllText(file, text);
        using var shell = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell",
            $"-NoProfile -Command \"Set-Clipboard -Value (Get-Content -Raw -LiteralPath '{file}')\"") { UseShellExecute = false, CreateNoWindow = true })!;
        shell.WaitForExit(30_000);
    }

    /// <summary>
    /// A message of a type this version does not know shows its fallback text with the hint to update, and the room
    /// goes on: Grace's next message shows and the person's own goes out.
    /// </summary>
    private static async Task UnknownTypeAsync(AppRun app, Scene scene)
    {
        await scene.Grace.Client.SendUnknownType(scene.RoomId, "sticker", "A waving hand sticker");
        var unknown = app.WaitNamed("message", "A waving hand sticker");
        Assert.Contains(unknown.FindAllDescendants(), e => AppRun.NameOf(e).Contains("Update Buccanet to see this message"));
        app.Shot("04-unknown-type");
        await scene.Grace.Client.QueueText(scene.RoomId, "Still talking after the sticker");
        app.WaitNamed("message", "Still talking after the sticker");
        Steps.Send(app, "And so am I");
        app.WaitNamed("message", "And so am I", "delivered");
    }

    /// <summary>
    /// With another room open, a message and a reaction from Grace each build a notification, the message's with a
    /// reply box; opening the room reads it and clears the room's notifications.
    /// </summary>
    private static async Task NotificationsAsync(AppRun app, Scene scene)
    {
        Steps.CreateGroup(app, "Elsewhere");
        var from = app.TraceLines().Length;
        await scene.Grace.Client.QueueText(scene.RoomId, "Are you there?");
        Traced(app, from, $"notification: room {scene.RoomId} with 1 lines, reply offered");
        await scene.Grace.Client.React(scene.RoomId, await scene.Grace.MessageIdAsync(scene.RoomId, Hello), "❤️");
        Traced(app, from, $"notification: reaction ❤️ in room {scene.RoomId}");
        app.Shot("05-notified");
        app.Select("room", e => AppRun.NameOf(e).Contains(Steps.Room));
        app.WaitNamed("message", "Are you there?");
        Traced(app, from, $"notification: room {scene.RoomId} cleared");
    }

    private static void Traced(AppRun app, int from, string line) =>
        Assert.True(FlaUI.Core.Tools.Retry.WhileFalse(() => app.TraceLines().Skip(from).Any(l => l.EndsWith(line, StringComparison.Ordinal)),
            TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(200)).Result, $"The app never traced: {line}");
}
