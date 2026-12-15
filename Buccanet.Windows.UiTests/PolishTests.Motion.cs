using FlaUI.Core.AutomationElements;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>Menus, busy states and movement, read from the elements and from what the app traced.</summary>
public sealed partial class PolishTests
{
    /// <summary>
    /// With the newest message at the bottom of the window, its menu opens upward and stays whole inside the window;
    /// the menu's own opening runs between Opening and Opened.
    /// </summary>
    private static async Task MenuInsideWindowAsync(AppRun app, Scene scene)
    {
        for (var i = 1; i <= 14; i++) await scene.Grace.Client.QueueText(scene.RoomId, $"Line {i} of the plan");
        var newest = app.WaitNamed("message", "Line 14 of the plan");
        var from = app.TraceLines().Length;
        app.ContextMenu(newest);
        var menu = app.Find("react-1").Parent;
        while (menu.Parent is { } parent && parent.ControlType != FlaUI.Core.Definitions.ControlType.Window && menu.ControlType != FlaUI.Core.Definitions.ControlType.Menu) menu = parent;
        var window = app.Window.BoundingRectangle;
        var box = menu.BoundingRectangle;
        Assert.True(box.Top >= window.Top && box.Bottom <= window.Bottom && box.Left >= window.Left && box.Right <= window.Right,
            $"The menu {box} leaves the window {window}.");
        Assert.True(box.Bottom <= newest.BoundingRectangle.Bottom, "The menu of the newest message did not open upward.");
        Assert.Contains(TraceSince(app, from), line => line.Contains("menu: opened"));
        app.Shot("05-menu-inside");
        app.Press(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        app.Gone("react-1");
    }

    /// <summary>Making the device and the group showed their busy state while the work ran, and gave it back after.</summary>
    private static void BusyStates(AppRun app)
    {
        var trace = app.TraceLines();
        foreach (var what in new[] { "onboarding", "new group" })
        {
            var on = Array.FindIndex(trace, line => line.EndsWith($"busy: {what} on", StringComparison.Ordinal));
            var off = Array.FindIndex(trace, line => line.EndsWith($"busy: {what} off", StringComparison.Ordinal));
            Assert.True(on >= 0 && off > on, $"No busy state for {what}.");
        }
    }

    /// <summary>Joining from a link shows the Join button waiting until the request is made.</summary>
    private static async Task JoinBusyAsync(AppRun app)
    {
        var rosa = await SecondDevice.CreateAsync("Rosa Parks");
        var room = await rosa.Client.CreateRoom("Busy test", Buccanet.Sdk.BuccanetFfiMethods.DefaultRoomPolicy());
        var link = await rosa.Client.CreateInvite(room.RoomId);
        var from = app.TraceLines().Length;
        app.Click("join");
        app.Type("join-link", link);
        app.WaitNamed("join-name", "Busy test");
        app.Click("PrimaryButton");
        Assert.True(FlaUI.Core.Tools.Retry.WhileFalse(() => TraceSince(app, from).Any(line => line.EndsWith("busy: join off", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(200)).Result, "The join never gave its button back.");
        Assert.Contains(TraceSince(app, from), line => line.EndsWith("busy: join on", StringComparison.Ordinal));
        app.Shot("06-join-requested");
        app.Select("room", e => AppRun.NameOf(e).Contains(Steps.Room));
    }

    /// <summary>
    /// A reaction's pill grows in from 0.85 and fades in over 180 ms; taken back while it still grows, it turns and
    /// leaves the same way, then goes.
    /// </summary>
    private static async Task PillsAsync(AppRun app, Scene scene)
    {
        var helloId = await scene.Grace.MessageIdAsync(scene.RoomId, Hello);
        var from = app.TraceLines().Length;
        await scene.Grace.Client.React(scene.RoomId, helloId, "🎉");
        app.WaitNamed("message", Hello, "🎉 1");
        var entered = Lines(app, from, "pill 🎉: goes to scale 1 and opacity 1");
        Assert.Contains(entered.Trace, line => line.Contains("pill 🎉: enters from scale 0.85 and opacity 0 over 180 ms"));
        app.Shot("07-pill-in");
        from = app.TraceLines().Length;
        await scene.Grace.Client.React(scene.RoomId, helloId, "🚀");
        // Taken back within the pill's 180 ms, as a person who changes their mind at once.
        await Task.Delay(120);
        await scene.Grace.Client.React(scene.RoomId, helloId, "🎉");
        var gone = Lines(app, from, "pill 🚀: removed");
        var enter = gone.Trace.FindIndex(line => line.Contains("pill 🚀: enters from scale 0.85"));
        var leave = gone.Trace.FindIndex(line => line.Contains("pill 🚀: leaves to scale 0.85 and opacity 0 over 180 ms"));
        Assert.True(enter >= 0 && leave > enter, "The pill that was taken back did not enter, then leave.");
        AppRun.Note($"motion: a pill taken back {Millis(gone.Trace[leave]) - Millis(gone.Trace[enter])} ms after it began to grow left from where it stood");
        app.Gone("message", e => AppRun.NameOf(e).Contains("🚀"));
        app.Shot("08-pill-gone");
    }

    private static (List<string> Trace, string Line) Lines(AppRun app, int from, string awaited)
    {
        var line = FlaUI.Core.Tools.Retry.WhileNull(() => TraceSince(app, from).FirstOrDefault(l => l.Contains(awaited)),
            TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(200)).Result ?? throw new InvalidOperationException($"The app never traced: {awaited}");
        return (TraceSince(app, from), line);
    }

    private static double Millis(string line) => DateTimeOffset.Parse(line[..line.IndexOf(' ')], System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds();

    /// <summary>The viewer grows in from 0.92 and fades in over 200 ms as a picture opens.</summary>
    private static void Viewer(AppRun app, string folder)
    {
        var from = app.TraceLines().Length;
        app.Click("attach");
        app.Click("AttachGallery");
        app.PickFile(TestFiles.Picture(folder, "polish.bmp", 40));
        app.Click("PrimaryButton");
        app.Click("media-tile");
        app.Find("viewer-image");
        Lines(app, from, "viewer: grows in from scale 0.92 and opacity 0 over 200 ms");
        app.Shot("09-viewer");
        app.Click("viewer-close");
        app.Gone("viewer-close");
    }
}
