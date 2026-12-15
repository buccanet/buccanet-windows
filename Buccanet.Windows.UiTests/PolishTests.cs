using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// The finish of the app, read from its elements and its trace: spacing on the 4 px scale, icon buttons of 40 px at
/// least, actions on a message that show on hover only, the looks of hover and press, a menu kept inside the window,
/// busy states, the movement of reaction pills and of the viewer, and rows that keep their element as they change.
/// </summary>
public sealed partial class PolishTests
{
    private const string Hello = "Hello from Windows";

    [Fact]
    public async Task FinishOnScreen()
    {
        using var motion = SystemMotion.TurnOn();
        using var scene = await Scene.StartAsync("pl-");
        var app = scene.App;
        app.Maximize();
        Spacing(app);
        HitTargets(app);
        HoverOnly(app);
        PointerStates(app);
        await MenuInsideWindowAsync(app, scene);
        BusyStates(app);
        await JoinBusyAsync(app);
        await PillsAsync(app, scene);
        Viewer(app, scene.Data);
        await RowsKeepTheirElementAsync(app, scene);
        await BubbleStatesAsync(app, scene);
        await PhotoAsync(app, scene);
    }

    /// <summary>The composer's field and buttons stand 8 px apart, and the header's icon buttons on the 4 px scale.</summary>
    private static void Spacing(AppRun app)
    {
        var emoji = app.Find("emoji").BoundingRectangle;
        var attach = app.Find("attach").BoundingRectangle;
        var field = app.Find("composer").BoundingRectangle;
        var voice = app.Find("voice").BoundingRectangle;
        Assert.Equal(8, attach.Left - emoji.Right);
        Assert.Equal(8, field.Left - attach.Right);
        Assert.Equal(8, voice.Left - field.Right);
        var header = new[] { "join", "new-room", "more" }.Select(id => app.Find(id).BoundingRectangle).OrderBy(r => r.Left).ToList();
        for (var i = 1; i < header.Count; i++) Assert.Equal(0, (header[i].Left - header[i - 1].Right) % 4);
        app.Shot("01-spacing");
    }

    /// <summary>The app's icon buttons on this screen: the room list's, the room header's and the composer's.</summary>
    private static readonly string[] IconIds = ["join", "new-room", "more", "invite", "InfoButton", "RoomSearchButton", "emoji", "attach", "voice"];

    /// <summary>
    /// Every icon button the app draws is 40 px wide and high at least; the navigation's pane button and the window's
    /// caption buttons are WinUI's and Windows' own, at their own sizes.
    /// </summary>
    private static void HitTargets(AppRun app)
    {
        var small = IconIds.Select(id => app.Find(id))
            .Where(b => b.BoundingRectangle.Width < 40 || b.BoundingRectangle.Height < 40)
            .Select(b => $"{b.AutomationId} {b.BoundingRectangle.Width}x{b.BoundingRectangle.Height}").ToList();
        Assert.True(small.Count == 0, "Icon buttons under 40 px: " + string.Join(", ", small));
        app.Shot("02-hit-targets");
    }

    /// <summary>Whether a button shows no words, only its icon.</summary>
    private static bool IconOnly(AutomationElement button) =>
        button.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).All(t => !AppRun.NameOf(t).Any(char.IsLetter));

    /// <summary>
    /// A message carries no control of its own: its actions button shows only while the mouse is over it, and the
    /// header's commands are icons.
    /// </summary>
    private static void HoverOnly(AppRun app)
    {
        var bubble = app.WaitNamed("message", Hello);
        Assert.Null(app.TryFind("message-actions"));
        Assert.Empty(bubble.FindAllDescendants(cf => cf.ByControlType(ControlType.Button)));
        MouseInput.MoveTo(Text(bubble));
        app.Find("message-actions");
        app.Shot("03-hover-actions");
        MouseInput.MoveTo(app.Find("composer").BoundingRectangle.Center());
        app.Gone("message-actions");
        foreach (var id in new[] { "invite", "InfoButton", "RoomSearchButton" }) Assert.True(IconOnly(app.Find(id)), $"{id} shows words.");
    }

    /// <summary>The middle of the words of a message.</summary>
    private static System.Drawing.Point Text(AutomationElement bubble) =>
        bubble.FindAllDescendants().Where(e => e.Patterns.Text.IsSupported).First().BoundingRectangle.Center();

    /// <summary>
    /// A button, a chip and a room row each look different under the mouse, and again while pressed; let go away from
    /// them, nothing is pressed. The row is one not selected, as a person points at a room to open.
    /// </summary>
    private static void PointerStates(AppRun app)
    {
        Steps.CreateGroup(app, "Second room");
        var row = app.Find("room", e => AppRun.NameOf(e).Contains(Steps.Room));
        var away = app.Find("composer").BoundingRectangle.Center();
        MouseInput.MoveTo(away);
        app.Pixels("composer");
        foreach (var element in new[] { app.Find("more"), app.Find("filter-unread"), row })
        {
            // Read as they are: bringing the window in front again could end the hover or the press being read.
            var rest = app.Pixels(element, front: false);
            MouseInput.MoveTo(element.BoundingRectangle.Center());
            Assert.True(Changes(app, element, [rest], front: false), $"{element.AutomationId} looks the same under the mouse.");
            app.Shot($"04-over-{element.AutomationId}", front: false);
            var over = app.Pixels(element, front: false);
            MouseInput.Press(element.BoundingRectangle.Center());
            try
            {
                Assert.True(Changes(app, element, [rest, over], front: false), $"{element.AutomationId} looks the same pressed.");
                app.Shot($"04-pressed-{element.AutomationId}", front: false);
            }
            finally
            {
                MouseInput.MoveTo(away);
                MouseInput.Release(away);
            }
        }
        app.Select("room", e => AppRun.NameOf(e).Contains(Steps.Room));
        app.WaitNamed("room-title", Steps.Room);
    }

    /// <summary>Whether the element comes to look different from every look given.</summary>
    private static bool Changes(AppRun app, AutomationElement element, string[] looks, bool front = true) =>
        Retry.WhileFalse(() => !looks.Contains(app.Pixels(element, front)), TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(100)).Result;

    /// <summary>The trace lines the app wrote since the given count of lines.</summary>
    private static List<string> TraceSince(AppRun app, int from) => app.TraceLines().Skip(from).ToList();
}
