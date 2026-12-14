using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Touch and appearance on screen, with real touch injected through Windows: a double tap reacts, a swipe right
/// replies while a vertical drag scrolls, a press held opens the menu, a pinch zooms the viewer; and the appearance
/// setting repaints the window at once.
/// </summary>
public sealed class TouchTests
{
    private const string Hello = "Hello from Windows";

    [Fact]
    public async Task TouchAndAppearance()
    {
        using var scene = await Scene.StartAsync("tc-");
        var app = scene.App;
        Appearance(app);
        if (!TouchReaches(app)) return;
        DoubleTap(app);
        Swipe(app);
        Hold(app);
        Pinch(app, scene.Data);
    }

    /// <summary>
    /// A tap on the menu button opens it when injected touch reaches the app; the runner's desktop may not deliver it,
    /// which outcomes.txt then says.
    /// </summary>
    private static bool TouchReaches(AppRun app)
    {
        // A finger works on the screen: the window fills it, whatever moved it since the walk began.
        app.Maximize();
        Touch.Tap(Middle(app.Find("more")));
        if (app.TryWait("menu-settings", null, TimeSpan.FromSeconds(5)) is not null)
        {
            app.Press(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
            app.Gone("menu-settings");
            AppRun.Note("touch: injected touch reached the app");
            return true;
        }
        app.Shot("00-touch-not-delivered");
        AppRun.Note("touch: injected touch did not reach the app on the runner's desktop, so the touch steps did not run");
        return false;
    }

    private static System.Drawing.Point Middle(AutomationElement element) => element.BoundingRectangle.Center();

    /// <summary>
    /// The middle of the message's text: the message's row spans the timeline's width, and its middle can fall on the
    /// empty side of the row, where a finger touches the timeline itself.
    /// </summary>
    private static System.Drawing.Point OnText(AppRun app)
    {
        var bubble = app.WaitNamed("message", Hello);
        var inside = bubble.FindAllDescendants().Where(e => !e.IsOffscreen && e.BoundingRectangle.Width > 0).ToList();
        var text = inside.FirstOrDefault(e => AppRun.NameOf(e).Contains(Hello))
            ?? inside.FirstOrDefault(e => e.ControlType is FlaUI.Core.Definitions.ControlType.Text or FlaUI.Core.Definitions.ControlType.Document)
            ?? throw new InvalidOperationException($"The message shows no text among: {string.Join(", ", inside.Select(e => $"{e.ControlType} '{AppRun.NameOf(e)}'"))}");
        return Middle(text);
    }

    private static void DoubleTap(AppRun app)
    {
        // Injected taps are sometimes dropped by the runner's desktop, and a tap the app missed leaves a word selected
        // by the other: a tap on the field clears it, as a person does, before the double tap is made again.
        for (var attempt = 0; attempt < 3 && app.TryWait("reaction", e => AppRun.NameOf(e).Contains("👍"), TimeSpan.FromSeconds(3)) is null; attempt++)
        {
            if (attempt > 0) Touch.Tap(Middle(app.Find("composer")));
            Touch.DoubleTap(OnText(app));
        }
        app.WaitNamed("reaction", "👍", "1");
        app.Shot("01-double-tap");
    }

    /// <summary>A drag down over the bubble scrolls and replies to nothing; a swipe right past the threshold replies.</summary>
    private static void Swipe(AppRun app)
    {
        var bubble = OnText(app);
        Touch.Swipe(bubble, bubble with { Y = bubble.Y + 120 });
        // The timeline springs back from the drag before the next finger: a finger put down while it still moves stops
        // the timeline's movement and goes to the timeline, as it does under a person's finger.
        Thread.Sleep(1500);
        Assert.Null(app.TryFind("composer-banner"));
        bubble = OnText(app);
        Touch.Swipe(bubble with { X = bubble.X - 60 }, bubble with { X = bubble.X + 60 });
        app.WaitNamed("composer-banner", "Replying to");
        app.Shot("02-swipe-reply");
        app.Press(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        app.Gone("composer-banner");
    }

    private static void Hold(AppRun app)
    {
        Touch.Hold(OnText(app), TimeSpan.FromSeconds(1.2));
        app.Find("react-1");
        app.Shot("03-held-menu");
        // A finger closes the menu as a person does, with a tap outside it, on the field to write in.
        Touch.Tap(Middle(app.Find("composer")));
        app.Gone("react-1");
    }

    /// <summary>A picture opened in the viewer zooms under two fingers moving apart.</summary>
    private static void Pinch(AppRun app, string folder)
    {
        app.Click("attach");
        app.Click("AttachGallery");
        app.PickFile(TestFiles.Picture(folder, "pinch.bmp", 50));
        app.Click("PrimaryButton");
        app.Click("media-tile");
        app.Find("viewer-image");
        Touch.Pinch(Middle(app.Find("viewer-zoom")), 80, 400);
        Assert.True(Retry.WhileFalse(() => app.Find("viewer-zoom").Patterns.Scroll.Pattern.HorizontalViewSize.Value < 70, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result, "The pinch did not zoom.");
        app.Shot("04-pinched");
        app.Press(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        app.Gone("viewer-close");
    }

    /// <summary>Dark in Settings repaints the open window at once; Light brings it back.</summary>
    private static void Appearance(AppRun app)
    {
        var light = app.Pixels("rooms");
        app.Click("more");
        app.Click("menu-settings");
        app.Select("appearance-dark");
        app.Click("CloseButton");
        Assert.True(Retry.WhileFalse(() => app.Pixels("rooms") != light, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result, "The window did not turn dark.");
        app.Shot("05-dark");
        app.Click("more");
        app.Click("menu-settings");
        app.Select("appearance-light");
        app.Click("CloseButton");
        Assert.True(Retry.WhileFalse(() => app.Pixels("rooms") == light, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result, "The window did not turn light again.");
        app.Shot("06-light-again");
    }
}
