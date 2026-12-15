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
        // Windows animates, as by default, so the bubble's spring back runs as a person sees it.
        using var motion = SystemMotion.TurnOn();
        using var scene = await Scene.StartAsync("tc-");
        var app = scene.App;
        Appearance(app);
        if (!TouchReaches(app)) return;
        DoubleTap(app);
        Swipe(app);
        Hold(app);
        MouseAndPen(app);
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
        // Injected taps are sometimes dropped by the runner's desktop: the double tap is made again until it lands.
        for (var attempt = 0; attempt < 3 && app.TryWait("reaction", e => AppRun.NameOf(e).Contains("👍"), TimeSpan.FromSeconds(3)) is null; attempt++)
        {
            Touch.DoubleTap(OnText(app));
        }
        app.WaitNamed("reaction", "👍", "1");
        app.Shot("01-double-tap");
    }

    /// <summary>
    /// A drag down over the bubble scrolls and replies to nothing; a short swipe right stops before the 56 px threshold
    /// and replies to nothing; a long one follows the finger up to 80 px, shows the reply icon whole and replies.
    /// </summary>
    private static void Swipe(AppRun app)
    {
        var bubble = OnText(app);
        Touch.Swipe(bubble, bubble with { Y = bubble.Y + 120 });
        // The timeline springs back from the drag before the next finger: a finger put down while it still moves stops
        // the timeline's movement and goes to the timeline, as it does under a person's finger.
        Thread.Sleep(1500);
        Assert.Null(app.TryFind("composer-banner"));
        bubble = OnText(app);
        var from = app.TraceLines().Length;
        Touch.Swipe(bubble with { X = bubble.X - 25 }, bubble with { X = bubble.X + 25 });
        var shortEnd = SwipeEnd(app, from);
        Assert.InRange(shortEnd, 1, 55);
        BackInPlace(app, from, bubble);
        Assert.Null(app.TryFind("composer-banner"));
        from = app.TraceLines().Length;
        Touch.Swipe(bubble with { X = bubble.X - 60 }, bubble with { X = bubble.X + 60 });
        app.WaitNamed("composer-banner", "Replying to");
        Assert.Equal(80, SwipeEnd(app, from));
        Assert.Contains(app.TraceLines().Skip(from), line => line.Contains("with the reply icon at 1.00"));
        BackInPlace(app, from, bubble);
        app.Shot("02-swipe-reply");
        app.Press(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        app.Gone("composer-banner");
    }

    /// <summary>
    /// Let go, the bubble springs back over about 250 ms and stands where it stood before the swipe: its words are
    /// at the same place on screen, and the app traced it back at 0.
    /// </summary>
    private static void BackInPlace(AppRun app, int from, System.Drawing.Point home)
    {
        const string Back = "bubble: swipe back at 0";
        var back = Retry.WhileNull(() => app.TraceLines().Skip(from).LastOrDefault(l => l.Contains(Back)),
            TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(100)).Result ?? throw new InvalidOperationException("The bubble never came back to its place.");
        var spring = app.TraceLines().Skip(from).Last(l => l.Contains("bubble: swipe springs back from"));
        AppRun.Note(FormattableString.Invariant($"swipe: {spring[(spring.IndexOf("from", StringComparison.Ordinal))..spring.IndexOf(" on ", StringComparison.Ordinal)]}, back at 0 after {(Time(back) - Time(spring)).TotalMilliseconds:0} ms"));
        Assert.Equal(home.X, OnText(app).X, 1.0);
    }

    private static DateTimeOffset Time(string line) => DateTimeOffset.Parse(line[..line.IndexOf(' ')], System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>How far the bubble followed the finger, as the app traced when the swipe ended.</summary>
    private static int SwipeEnd(AppRun app, int from)
    {
        const string Marker = "bubble: swipe ended at ";
        var line = Retry.WhileNull(() => app.TraceLines().Skip(from).LastOrDefault(l => l.Contains(Marker)),
            TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result ?? throw new InvalidOperationException("The swipe never ended.");
        var after = line[(line.IndexOf(Marker, StringComparison.Ordinal) + Marker.Length)..];
        return int.Parse(after[..after.IndexOf(' ')], System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Held, the message opens its menu: the other rows dim to 0.55 and the held one stays as it was.</summary>
    private static void Hold(AppRun app)
    {
        var from = app.TraceLines().Length;
        Touch.Hold(OnText(app), TimeSpan.FromSeconds(1.2));
        app.Find("react-1");
        app.Shot("03-held-menu");
        Assert.Contains(app.TraceLines().Skip(from), line => line.Contains("other rows at 0.55") && line.EndsWith(" at 1"));
        // A finger closes the menu as a person does, with a tap outside it, on the field to write in.
        Touch.Tap(Middle(app.Find("composer")));
        app.Gone("react-1");
        Assert.Contains(app.TraceLines().Skip(from), line => line.Contains("other rows at 1,"));
    }

    /// <summary>
    /// The mouse and the pen dragged right across the text select it: the bubble takes no swipe from them, so it
    /// neither moves nor replies. The pen may not reach the app on the runner's desktop, which outcomes.txt then says.
    /// </summary>
    private static void MouseAndPen(AppRun app)
    {
        var bubble = OnText(app);
        var from = app.TraceLines().Length;
        // The mouse comes onto the message from the field below, as a hand moves it.
        MouseInput.MoveTo(Middle(app.Find("composer")));
        AppRun.Drag(bubble with { X = bubble.X - 60 }, bubble with { X = bubble.X + 60 });
        Thread.Sleep(1000);
        Assert.Null(app.TryFind("composer-banner"));
        Assert.DoesNotContain(app.TraceLines().Skip(from), line => line.Contains("swipe started"));
        app.Shot("03b-mouse-selects");
        Assert.NotEmpty(SelectedText(app));
        Pen.Drag(bubble with { X = bubble.X - 60 }, bubble with { X = bubble.X + 60 });
        Thread.Sleep(1000);
        Assert.Null(app.TryFind("composer-banner"));
        Assert.DoesNotContain(app.TraceLines().Skip(from), line => line.Contains("swipe started"));
        AppRun.Note(app.TraceLines().Skip(from).Any(line => line.Contains("bubble: Pen pressed"))
            ? "pen: an injected pen reached the app and did not swipe"
            : "pen: an injected pen did not reach the app on the runner's desktop");
        app.Shot("03c-pen");
        app.Press(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
    }

    /// <summary>The text the message's body has selected, read through the text pattern of the part that holds its words.</summary>
    private static string SelectedText(AppRun app)
    {
        var body = app.WaitNamed("message", Hello).FindAllDescendants()
            .Where(e => e.Patterns.Text.IsSupported)
            .First(e => e.Patterns.Text.Pattern.DocumentRange.GetText(-1).Contains(Hello));
        return string.Concat(body.Patterns.Text.Pattern.GetSelection().Select(range => range.GetText(-1)));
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

    /// <summary>
    /// Dark in Settings repaints the open window at once, the room list and the bubbles already on screen; Light brings
    /// them back.
    /// </summary>
    private static void Appearance(AppRun app)
    {
        // The bubble's ticks settle first, and the mouse rests on the field, away from the bubble whose actions it
        // would show, so only the theme changes its look.
        app.WaitNamed("message", Hello, "delivered");
        MouseInput.MoveTo(Middle(app.Find("composer")));
        var light = app.Pixels("rooms");
        var bubble = app.Pixels(app.WaitNamed("message", Hello));
        app.Click("more");
        app.Click("menu-settings");
        app.Select("appearance-dark");
        app.Click("CloseButton");
        Assert.True(Retry.WhileFalse(() => app.Pixels("rooms") != light, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result, "The window did not turn dark.");
        Assert.True(Retry.WhileFalse(() => app.Pixels(app.WaitNamed("message", Hello)) != bubble, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result, "The bubble kept its light look.");
        app.Shot("05-dark");
        app.Click("more");
        app.Click("menu-settings");
        app.Select("appearance-light");
        app.Click("CloseButton");
        Assert.True(Retry.WhileFalse(() => app.Pixels("rooms") == light, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result, "The window did not turn light again.");
        Assert.True(Retry.WhileFalse(() => app.Pixels(app.WaitNamed("message", Hello)) == bubble, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result, "The bubble did not turn light again.");
        app.Shot("06-light-again");
    }
}
