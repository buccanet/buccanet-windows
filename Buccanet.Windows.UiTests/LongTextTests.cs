using FlaUI.Core.AutomationElements;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Two messages of 16,000 characters from Grace, one a single word and one of words: each shows its first 30 lines with
/// Read more, the single word breaks inside the bubble, Read more opens it whole in place, and opening the room,
/// scrolling and resizing keep the window answering, as the gaps between frames the app traced say.
/// </summary>
public sealed class LongTextTests
{
    /// <summary>The longest the window may stand still between two frames while it lays the long messages out.</summary>
    private const double SmoothMs = 500;

    private static readonly string OneWord = new('w', 16_000);
    private static readonly string Words = string.Concat(Enumerable.Repeat("long words in a long message ", 600))[..16_000];

    [Fact]
    public async Task LongMessages()
    {
        using var scene = await Scene.StartAsync("lg-", _ => new Dictionary<string, string> { ["BUCCANET_WATCH_FRAMES"] = "1" });
        var app = scene.App;
        app.Maximize();
        var from = app.TraceLines().Length;
        // The single word comes last, so it stands in view at the end of the room, the message of words above it.
        await scene.Grace.Client.QueueText(scene.RoomId, Words);
        await scene.Grace.Client.QueueText(scene.RoomId, OneWord);
        var words = Collapsed(app, "long words in a long message");
        var word = Collapsed(app, "wwwwwwwwww");
        Measure(app, ref from, "arriving");
        app.Shot("01-collapsed");
        var timeline = app.Find("timeline-scroller").BoundingRectangle;
        Assert.True(word.BoundingRectangle.Right <= timeline.Right, "The single word ran out of the timeline instead of breaking.");
        var body = BodyOf(word).BoundingRectangle;
        Assert.True(body.Height > 10 * 16, $"The single word did not break over many lines: its text stands {body.Width}x{body.Height}.");
        Preview(app);
        ReadMore(app, word);
        Measure(app, ref from, "opening one whole");
        app.WheelUp("timeline-scroller", 40);
        app.Press(VirtualKeyShort.END, "timeline-scroller");
        Measure(app, ref from, "scrolling");
        app.Resize(800, 600);
        app.Maximize();
        Measure(app, ref from, "resizing");
        Steps.CreateGroup(app, "Quiet room");
        app.Select("room", e => AppRun.NameOf(e).Contains(Steps.Room));
        app.WaitNamed("message", "long words in a long message");
        Measure(app, ref from, "opening the room");
        app.Shot("03-reopened");
        Assert.NotNull(words);
    }

    /// <summary>
    /// The room's row shows the first line of the last message cut after about 100 characters with an ellipsis, in
    /// its text and in what a screen reader reads, never the whole message.
    /// </summary>
    private static void Preview(AppRun app)
    {
        var preview = app.WaitNamed("room-preview", "wwwwwwwwww");
        var text = AppRun.NameOf(preview);
        Assert.True(text.Length < 140 && text.EndsWith('…'), $"The row's preview carries {text.Length} characters.");
        var row = app.Find("room", e => AppRun.NameOf(e).Contains(Steps.Room));
        Assert.True(AppRun.NameOf(row).Length < 200, $"The row's name carries {AppRun.NameOf(row).Length} characters.");
        Assert.All(row.FindAllDescendants(), e => Assert.True(AppRun.NameOf(e).Length < 200, $"A part of the row carries {AppRun.NameOf(e).Length} characters."));
    }

    /// <summary>A long message as it arrives: cut at 30 lines, Read more under it.</summary>
    private static AutomationElement Collapsed(AppRun app, string start)
    {
        var bubble = app.WaitNamed("message", start);
        Assert.NotNull(bubble.FindFirstDescendant(cf => cf.ByAutomationId("read-more")));
        Assert.True(bubble.BoundingRectangle.Height < 40 * 24, $"The message of 16,000 characters stands {bubble.BoundingRectangle.Height} px high, uncut.");
        return bubble;
    }

    /// <summary>
    /// Read more opens the message whole where it stands, and goes: the room grows by the lines it showed, read from
    /// the share of the room the view holds, since the message now stands taller than the view.
    /// </summary>
    private static void ReadMore(AppRun app, AutomationElement bubble)
    {
        var scroller = app.Find("timeline-scroller").Patterns.Scroll.Pattern;
        var cut = scroller.VerticalViewSize.Value;
        app.Activate(bubble.FindFirstDescendant(cf => cf.ByAutomationId("read-more"))!);
        Assert.True(FlaUI.Core.Tools.Retry.WhileFalse(() => app.Find("timeline-scroller").Patterns.Scroll.Pattern.VerticalViewSize.Value < cut / 3,
            TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(200)).Result, $"Read more did not open the message whole: the view held {cut:0}% of the room.");
        Assert.Null(app.WaitNamed("message", "wwwwwwwwww").FindFirstDescendant(cf => cf.ByAutomationId("read-more")));
        app.Shot("02-read-more");
    }

    /// <summary>The part of a message that holds its words.</summary>
    private static AutomationElement BodyOf(AutomationElement bubble) =>
        bubble.FindAllDescendants().Where(e => e.Patterns.Text.IsSupported).OrderByDescending(e => e.BoundingRectangle.Height).First();

    /// <summary>The longest gap between frames since the last measure, kept in outcomes.txt and held under the bound.</summary>
    private static void Measure(AppRun app, ref int from, string what)
    {
        Thread.Sleep(2500);
        var lines = app.TraceLines();
        var gaps = lines.Skip(from).Where(line => line.Contains("frames: longest gap ")).Select(Gap).ToList();
        from = lines.Length;
        Assert.NotEmpty(gaps);
        AppRun.Note(FormattableString.Invariant($"long text: {what}, the longest gap between frames was {gaps.Max():0} ms"));
        Assert.True(gaps.Max() < SmoothMs, FormattableString.Invariant($"The window stood still {gaps.Max():0} ms while {what}."));
    }

    private static double Gap(string line)
    {
        var after = line[(line.IndexOf("longest gap ", StringComparison.Ordinal) + "longest gap ".Length)..];
        return double.Parse(after[..after.IndexOf(' ')], System.Globalization.CultureInfo.InvariantCulture);
    }
}
