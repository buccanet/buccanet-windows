using FlaUI.Core.AutomationElements;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Wave 1 reading position on screen: a run of one author named once, the unread count and line, the composer focused
/// on opening, a draft kept per room, paging back to the start, the jump button with its count, and a quote that jumps
/// to its message.
/// </summary>
public sealed class ReadingTests
{
    private const string Hello = "Hello from Windows";
    private const string Fillers = "Filler";
    private const int FillerCount = 60;

    private static bool IsRoom(AutomationElement e) => AppRun.NameOf(e).Contains(Steps.Room);

    private static bool IsOther(AutomationElement e) => AppRun.NameOf(e).Contains("Other room");

    [Fact]
    public async Task ReadingPosition()
    {
        using var scene = await Scene.StartAsync("r-");
        var app = scene.App;
        var helloId = await scene.Grace.MessageIdAsync(scene.RoomId, Hello);
        await RunOfOneAuthorAsync(app, scene.Grace, scene.RoomId);
        Steps.CreateGroup(app, "Other room");
        await UnreadAsync(app, scene.Grace, scene.RoomId);
        Draft(app);
        await HistoryAsync(app, scene.Grace, scene.RoomId);
        await NewBelowAsync(app, scene.Grace, scene.RoomId, helloId);
        DateJump(app);
        QuoteJump(app);
        Restart(scene);
    }

    /// <summary>Three messages of Grace in a row carry her name once.</summary>
    private static async Task RunOfOneAuthorAsync(AppRun app, SecondDevice grace, string roomId)
    {
        foreach (var text in new[] { "Run one", "Run two", "Run three" }) await grace.Client.QueueText(roomId, text);
        app.WaitNamed("message", "Run three");
        var names = app.Window.FindAllDescendants(cf => cf.ByAutomationId("author")).Count(e => AppRun.NameOf(e) == "Grace Hopper");
        Assert.Equal(1, names);
        app.Shot("01-run");
    }

    /// <summary>Two messages while the person is elsewhere: the row counts them, and opening shows the line above them.</summary>
    private static async Task UnreadAsync(AppRun app, SecondDevice grace, string roomId)
    {
        await grace.Client.QueueText(roomId, "Unread one");
        await grace.Client.QueueText(roomId, "Unread two");
        app.WaitNamed("room", Steps.Room, "2 unread");
        app.Shot("02-unread-count");
        app.Select("room", IsRoom);
        app.WaitNamed("timeline-note", "2 unread messages");
        app.Focused("composer");
        app.Shot("03-unread-line");
    }

    /// <summary>Text left in the composer shows as the room's draft in the list and comes back with its room.</summary>
    private static void Draft(AppRun app)
    {
        app.Type("composer", "Half a thought");
        app.Select("room", IsOther);
        app.WaitNamed("room-preview", "Half a thought");
        app.WaitText("Draft");
        app.Shot("04-draft");
        app.Select("room", IsRoom);
        app.WaitNamed("message", "Unread two");
        Assert.Equal("Half a thought", app.Value("composer"));
        app.Type("composer", "");
        app.Gone("room-preview", e => AppRun.NameOf(e).Contains("Half a thought"));
    }

    /// <summary>
    /// Sixty messages later, scrolling to the top through UI Automation, as a screen reader does, pages back to the
    /// room's first message; the view then stays there when a message arrives.
    /// </summary>
    private static async Task HistoryAsync(AppRun app, SecondDevice grace, string roomId)
    {
        for (var i = 1; i <= FillerCount; i++) await grace.Client.QueueText(roomId, $"{Fillers} {i}");
        app.WaitNamed("message", $"{Fillers} {FillerCount}");
        app.Select("room", IsOther);
        app.Select("room", IsRoom);
        app.WaitNamed("message", $"{Fillers} {FillerCount}");
        for (var attempt = 0; attempt < 10 && app.TryWait("message", e => AppRun.NameOf(e).Contains(Hello), TimeSpan.FromSeconds(2)) is null; attempt++)
        {
            app.ScrollToTop("timeline-scroller");
        }
        app.WaitNamed("message", Hello);
        var realized = app.Window.FindAllDescendants(cf => cf.ByAutomationId("message")).Length;
        Assert.True(realized < FillerCount, $"{realized} message rows were laid out for {FillerCount + 8} messages.");
        app.Shot("05-history-start");
    }

    /// <summary>
    /// Read from far above, Grace's reply to the person arrives: the jump button counts it and the row and the @ button
    /// mark the mention. The @ button goes to the reply and, read, the marks go. Read from above again, the jump button
    /// goes to the newest message and goes away.
    /// </summary>
    private static async Task NewBelowAsync(AppRun app, SecondDevice grace, string roomId, string helloId)
    {
        app.Find("jump");
        await grace.Client.QueueReply(roomId, "About your first message", helloId);
        app.WaitNamed("jump", "1 new");
        app.Find("room-mention");
        app.Shot("06-jump-count");
        app.Click("mention-jump");
        app.WaitNamed("message", "About your first message");
        app.Gone("mention-jump");
        app.Gone("room-mention");
        app.Shot("06b-mention-read");
        app.WheelUp("timeline-scroller", 30);
        await grace.Client.QueueText(roomId, "One more below");
        app.WaitNamed("jump", "1 new");
        app.Click("jump");
        app.WaitNamed("message", "One more below");
        app.Gone("jump");
    }

    /// <summary>
    /// A reply to the person's own first message left as a draft and the app closed: launched again, it opens the room
    /// where the person was reading, near the first message, with the draft and its reply bar, Replying to You, back.
    /// </summary>
    private static void Restart(Scene scene)
    {
        scene.App.ContextMenu(scene.App.WaitNamed("message", Hello));
        scene.App.Click("action-reply");
        scene.App.Find("composer-banner");
        scene.App.Type("composer", "Kept across a restart");
        scene.App.WaitNamed("room-preview", "Kept across a restart");
        scene.App.Dispose();
        using var again = AppRun.Start(scene.Data, "Light", "en-US");
        again.Prefix = "r-";
        again.WaitNamed("room-title", Steps.Room);
        again.WaitNamed("message", Hello);
        Assert.Equal("Kept across a restart", again.Value("composer"));
        again.WaitNamed("composer-banner", "Replying to You");
        again.WaitNamed("composer-banner-text", Hello);
        again.Shot("08-restarted");
    }

    /// <summary>
    /// From the newest messages, the date picker of the room's search goes to the first message of the day chosen:
    /// today, which is the room's first message.
    /// </summary>
    private static void DateJump(AppRun app)
    {
        app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.SHIFT, VirtualKeyShort.KEY_F);
        app.Click("DateJump");
        var today = DateTime.Now;
        app.PickDay(today);
        app.WaitNamed("message", Hello);
        app.Shot("06c-date-jump");
        app.Press(VirtualKeyShort.ESCAPE);
    }

    /// <summary>The reply's quote, pressed from the newest page, brings the first message back into view.</summary>
    private static void QuoteJump(AppRun app)
    {
        app.Select("room", IsOther);
        app.Select("room", IsRoom);
        app.WaitNamed("message", "About your first message");
        app.Click("quote");
        app.WaitNamed("message", Hello);
        app.Shot("07-quote-jump");
    }
}
