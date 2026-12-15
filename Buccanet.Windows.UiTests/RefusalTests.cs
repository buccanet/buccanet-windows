using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Texts as written and texts refused, on screen: a text goes with its spaces and lines; one longer than a message may
/// be is not sent and offers Retry and Discard; an edit that long is refused with its words back in the field. The
/// notifications the app builds for a message and a reaction in a room out of view, and their removal once read.
/// </summary>
public sealed class RefusalTests
{
    private const string Hello = "Hello from Windows";

    /// <summary>One character over the 16,000 a message may hold.</summary>
    private static readonly string TooLong = new('x', 16_001);

    [Fact]
    public async Task RefusedAndNotified()
    {
        using var scene = await Scene.StartAsync("rf-");
        var app = scene.App;
        app.Maximize();
        AsWritten(app);
        NotSent(app);
        EditRefused(app);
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
    /// A text one character over the limit is not sent: the bubble says so with Retry and Discard; Retry fails the
    /// same way, and Discard takes it away.
    /// </summary>
    private static void NotSent(AppRun app)
    {
        app.Type("composer", TooLong);
        app.Press(VirtualKeyShort.ENTER, "composer");
        var failed = app.WaitNamed("message", "not sent");
        Assert.NotNull(failed.FindFirstDescendant(cf => cf.ByAutomationId("retry")));
        Assert.NotNull(failed.FindFirstDescendant(cf => cf.ByAutomationId("discard")));
        app.Shot("02-not-sent");
        app.Click("retry");
        app.WaitNamed("message", "not sent");
        app.Click("discard");
        app.Gone("message", e => AppRun.NameOf(e).Contains("not sent"));
        app.Shot("03-discarded");
    }

    /// <summary>An edit one character over the limit is refused: the notice says so and the words come back to the field.</summary>
    private static void EditRefused(AppRun app)
    {
        app.ContextMenu(app.WaitNamed("message", Hello));
        app.Click("action-edit");
        app.Type("composer", TooLong);
        app.Press(VirtualKeyShort.ENTER, "composer");
        app.Find("notice", e => e.FindAllDescendants().Any(d => AppRun.NameOf(d).Contains("refused your edit")));
        Assert.True(FlaUI.Core.Tools.Retry.WhileFalse(() => app.Value("composer") == TooLong, TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(200)).Result,
            "The refused edit's words did not come back to the field.");
        app.WaitNamed("message", Hello);
        app.Shot("04-edit-refused");
        app.Press(VirtualKeyShort.ESCAPE, "composer");
        app.Type("composer", "");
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
