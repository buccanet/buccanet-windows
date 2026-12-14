using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// The window's shortcuts on screen: typing their letters in the composer fires none, Alt and the arrows move between
/// rooms only from an empty field, Ctrl+K and Ctrl+F search the list and the room, Escape closes what is on top, and
/// Ctrl+/ and Settings show the shortcuts.
/// </summary>
public sealed class ShortcutsTests
{
    [Fact]
    public async Task Shortcuts()
    {
        using var scene = await Scene.StartAsync("kb-");
        var app = scene.App;
        Steps.CreateGroup(app, "Other room");
        app.Select("room", e => AppRun.NameOf(e).Contains(Steps.Room));
        app.WaitNamed("room-title", Steps.Room);
        TypingFiresNone(app);
        RoomSteps(app);
        Searches(app);
        Sheet(app);
    }

    /// <summary>
    /// Letters and a slash typed in the composer stay text; Alt and Up with text there leave the room as it is, though
    /// the room above is there to go to.
    /// </summary>
    private static void TypingFiresNone(AppRun app)
    {
        app.Keys("composer", "kf/");
        Assert.Equal("kf/", app.Value("composer"));
        app.Chord(VirtualKeyShort.ALT, VirtualKeyShort.UP);
        Thread.Sleep(500);
        app.WaitNamed("room-title", Steps.Room);
        Assert.Null(app.TryFind("room-search"));
        Assert.Null(app.TryFind("shortcut"));
        app.Shot("01-typing");
        app.Type("composer", "");
    }

    /// <summary>
    /// From an empty field, Alt and Up open the room above, Other room at the top of the list, and Alt and Down come
    /// back to Launch plan below it.
    /// </summary>
    private static void RoomSteps(AppRun app)
    {
        app.Find("composer").Focus();
        app.Chord(VirtualKeyShort.ALT, VirtualKeyShort.UP);
        app.WaitNamed("room-title", "Other room");
        app.Shot("02-previous-room");
        app.Find("composer").Focus();
        app.Chord(VirtualKeyShort.ALT, VirtualKeyShort.DOWN);
        app.WaitNamed("room-title", Steps.Room);
    }

    /// <summary>Ctrl+K goes to the list's search, Ctrl+F opens the room's search, and Escape closes it.</summary>
    private static void Searches(AppRun app)
    {
        app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_K);
        var field = app.Find("search").FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Edit));
        Assert.True(Retry.WhileFalse(() => field!.Properties.HasKeyboardFocus.ValueOrDefault, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result);
        app.Shot("03-ctrl-k");
        app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
        app.Find("room-search");
        app.Shot("04-ctrl-f");
        app.Press(VirtualKeyShort.ESCAPE);
        app.Gone("room-search");
    }

    /// <summary>Ctrl+/ shows the shortcuts and Escape closes the sheet; Settings shows them too.</summary>
    private static void Sheet(AppRun app)
    {
        app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.OEM_2);
        app.WaitNamed("shortcut", "Search in the open room");
        app.Shot("05-sheet");
        app.Press(VirtualKeyShort.ESCAPE);
        app.Gone("shortcut");
        app.Click("more");
        app.Click("menu-settings");
        app.Click("settings-KeyboardShortcuts");
        app.WaitNamed("shortcut", "Search rooms, people and messages");
        app.Click("CloseButton");
        app.Gone("shortcut");
    }
}
