using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Waves 1 and 2 of the composer on screen: the field growing with its lines, the caret kept per room, rapid sends in
/// order and a double Enter sending once, the ticks rising to read and staying there, copying a message, and emoji
/// from the picker with the recent first and Backspace taking a whole flag.
/// </summary>
public sealed class ComposerTests
{
    private static bool IsRoom(AutomationElement e) => AppRun.NameOf(e).Contains(Steps.Room);

    [Fact]
    public async Task Composing()
    {
        using var scene = await Scene.StartAsync("cp-");
        var app = scene.App;
        Grows(app);
        Steps.CreateGroup(app, "Other room");
        app.Select("room", IsRoom);
        CaretPerRoom(app);
        BlankRefused(app);
        RapidSends(app);
        await TicksAsync(app, scene.Grace, scene.RoomId);
        Copy(app);
        Emoji(app);
    }

    private static double Height(AppRun app) => app.Find("composer").BoundingRectangle.Height;

    /// <summary>The field grows line by line, then stops growing and scrolls.</summary>
    private static void Grows(AppRun app)
    {
        app.Type("composer", "one");
        var single = Height(app);
        app.Type("composer", "one\rtwo\rthree");
        Assert.True(Retry.WhileFalse(() => Height(app) > single, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result);
        var three = Height(app);
        app.Type("composer", string.Join("\r", Enumerable.Range(1, 30)));
        Assert.True(Retry.WhileFalse(() => Height(app) > three, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result);
        Assert.InRange(Height(app), three, 200);
        app.Shot("01-composer-grown");
        app.Type("composer", "");
    }

    /// <summary>The caret placed in the middle of a draft is where it was after visiting another room.</summary>
    private static void CaretPerRoom(AppRun app)
    {
        app.Type("composer", "Hello there");
        app.Press(VirtualKeyShort.HOME, "composer");
        for (var step = 0; step < 5; step++) app.Press(VirtualKeyShort.RIGHT);
        app.Select("room", e => AppRun.NameOf(e).Contains("Other room"));
        app.WaitNamed("room-title", "Other room");
        app.Select("room", IsRoom);
        app.WaitNamed("room-title", Steps.Room);
        app.Focused("composer");
        app.TypeHere(",");
        Assert.Equal("Hello, there", app.Value("composer"));
        app.Shot("02-caret-kept");
        app.Type("composer", "");
    }

    /// <summary>Spaces and empty lines alone are no message: Enter sends nothing and the send button stays hidden.</summary>
    private static void BlankRefused(AppRun app)
    {
        var before = app.Window.FindAllDescendants(cf => cf.ByAutomationId("message")).Length;
        app.Type("composer", "   \r  ");
        Assert.Null(app.TryFind("send"));
        app.Press(VirtualKeyShort.END, "composer");
        app.Press(VirtualKeyShort.ENTER, "composer");
        Thread.Sleep(1500);
        Assert.Equal(before, app.Window.FindAllDescendants(cf => cf.ByAutomationId("message")).Length);
        app.Shot("02b-blank-refused");
        app.Type("composer", "");
    }

    /// <summary>Three quick sends arrive in the order written; two Enters on one text send it once.</summary>
    private static void RapidSends(AppRun app)
    {
        foreach (var text in new[] { "First fast", "Second fast", "Third fast" })
        {
            app.Type("composer", text);
            app.Press(VirtualKeyShort.ENTER, "composer");
        }
        var tops = new[] { "First fast", "Second fast", "Third fast" }.Select(text => app.WaitNamed("message", text).BoundingRectangle.Top).ToList();
        Assert.Equal(tops.OrderBy(top => top).ToList(), tops);
        app.Type("composer", "Only once");
        app.Press(VirtualKeyShort.ENTER, "composer");
        app.Press(VirtualKeyShort.ENTER, "composer");
        app.WaitNamed("message", "Only once", "delivered");
        Thread.Sleep(2000);
        Assert.Equal(1, app.Window.FindAllDescendants(cf => cf.ByAutomationId("message")).Count(e => AppRun.NameOf(e).Contains("Only once")));
        app.Shot("03-rapid-sends");
    }

    /// <summary>A message climbs to delivered, then read once Grace reads, and a later change leaves it read.</summary>
    private static async Task TicksAsync(AppRun app, SecondDevice grace, string roomId)
    {
        app.Type("composer", "Ticks climb");
        app.Press(VirtualKeyShort.ENTER, "composer");
        app.WaitNamed("message", "Ticks climb", "delivered");
        app.Shot("04-delivered");
        await grace.ReadAllAsync(roomId);
        app.WaitNamed("message", "Ticks climb", "read");
        await grace.Client.React(roomId, await grace.MessageIdAsync(roomId, "Ticks climb"), "👍");
        app.WaitNamed("message", "Ticks climb", "read", "👍");
        app.Shot("05-read-stays");
    }

    /// <summary>Copy from the message menu puts the text on the clipboard, pasted back into the field.</summary>
    private static void Copy(AppRun app)
    {
        app.ContextMenu(app.WaitNamed("message", "Hello from Windows"));
        app.Click("action-copy");
        app.Type("composer", "");
        app.Find("composer").Focus();
        app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_V);
        Assert.True(Retry.WhileFalse(() => app.Value("composer") == "Hello from Windows", TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result);
        app.Shot("06-copied");
        app.Type("composer", "");
    }

    /// <summary>An emoji found by name goes in the field; reopened, the picker shows it first; Backspace takes a whole flag.</summary>
    private static void Emoji(AppRun app)
    {
        app.Click("emoji");
        app.Type("emoji-search", "thumbs");
        app.Click("emoji-cell", e => AppRun.NameOf(e).StartsWith("👍"));
        Assert.EndsWith("👍", app.Value("composer"));
        app.Click("emoji");
        var first = app.Find("emoji-cell");
        Assert.StartsWith("👍", AppRun.NameOf(first));
        app.Shot("07-emoji-recent");
        app.Press(VirtualKeyShort.ESCAPE);
        app.Type("composer", "flag 🇫🇷");
        app.Press(VirtualKeyShort.END, "composer");
        app.Press(VirtualKeyShort.BACK, "composer");
        Assert.Equal("flag ", app.Value("composer"));
        app.Type("composer", "");
    }
}
