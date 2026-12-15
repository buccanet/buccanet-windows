using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Wave 2 pins, stars and quotes on screen: the pinned bar moving from pin to pin, a starred message found from the
/// menu and opened at its place, and a quote whose message was deleted saying so without jumping.
/// </summary>
public sealed class MessagesTests
{
    private const string First = "Pin me first";
    private const string Second = "Pin me second";

    [Fact]
    public async Task PinsStarsAndQuotes()
    {
        using var scene = await Scene.StartAsync("ms-");
        var app = scene.App;
        await scene.Grace.Client.QueueText(scene.RoomId, First);
        await scene.Grace.Client.QueueText(scene.RoomId, Second);
        Pin(app, First);
        app.WaitNamed("pinned", First);
        Pin(app, Second);
        Pins(app);
        Stars(app);
        await DeletedQuoteAsync(app, scene.Grace, scene.RoomId);
        await EditedQuoteAsync(app, scene.Grace, scene.RoomId);
    }

    /// <summary>Grace answers her second pin, then edits it: the quote shows the message as it now reads.</summary>
    private static async Task EditedQuoteAsync(AppRun app, SecondDevice grace, string roomId)
    {
        var second = await grace.MessageIdAsync(roomId, Second);
        await grace.Client.QueueReply(roomId, "About my second pin", second);
        Bubble(app, "About my second pin");
        await grace.Client.EditMessage(roomId, second, "Pin me second, reworded");
        var reworded = Retry.WhileFalse(
            () => string.Join(" ", Bubble(app, "About my second pin").FindAllDescendants().Select(AppRun.NameOf)).Contains("reworded"),
            TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(250)).Result;
        Assert.True(reworded, "The quote kept the old wording.");
        app.Shot("05-edited-quote");
    }

    private static AutomationElement Bubble(AppRun app, string text) => app.WaitNamed("message", text);

    private static AutomationElement? QuoteOf(AppRun app) =>
        Bubble(app, "About my first pin").FindFirstDescendant(cf => cf.ByAutomationId("quote"));

    private static AutomationElement Quote(AppRun app) => QuoteOf(app) ?? throw new InvalidOperationException("The reply has no quote.");

    /// <summary>
    /// The words the reply's quote shows, its author and its line. A reply drawn without its quote fails at once, with
    /// the screen of that moment kept for a person to look at.
    /// </summary>
    private static string QuoteText(AppRun app)
    {
        if (QuoteOf(app) is { } quote) return string.Join(" ", quote.FindAllDescendants().Select(AppRun.NameOf));
        app.Shot("reply-without-quote");
        throw new InvalidOperationException("The reply was drawn without its quote.");
    }

    private static void Act(AppRun app, string text, string action)
    {
        app.ContextMenu(Bubble(app, text));
        app.Click(action);
    }

    /// <summary>Pins a message for the duration the dialog offers first.</summary>
    private static void Pin(AppRun app, string text)
    {
        Act(app, text, "action-pin");
        app.Click("PrimaryButton");
    }

    /// <summary>Two pins: the bar shows one at a time with its place, and each press jumps and moves to the next.</summary>
    private static void Pins(AppRun app)
    {
        app.WaitText("1/2");
        app.Shot("01-two-pins");
        app.Click("pinned");
        app.WaitNamed("pinned", Second);
        app.WaitText("2/2");
        app.Click("pinned");
        app.WaitNamed("pinned", First);
        app.Shot("02-pins-cycled");
    }

    /// <summary>A starred message is listed from the menu and opens at its place.</summary>
    private static void Stars(AppRun app)
    {
        Act(app, First, "action-star");
        app.WaitNamed("message", First, "starred");
        app.Click("more");
        app.Click("menu-starred");
        app.WaitNamed("starred-item", "Grace Hopper", First);
        app.Shot("03-starred");
        app.Click("starred-item");
        app.Gone("starred-item");
        app.WaitNamed("message", First);
    }

    /// <summary>Grace answers her first pin, then deletes it for everyone: the quote says so and does not jump.</summary>
    private static async Task DeletedQuoteAsync(AppRun app, SecondDevice grace, string roomId)
    {
        var first = await grace.MessageIdAsync(roomId, First);
        await grace.Client.QueueReply(roomId, "About my first pin", first);
        var reply = Bubble(app, "About my first pin");
        Assert.NotNull(reply.FindFirstDescendant(cf => cf.ByAutomationId("quote")));
        await grace.Client.DeleteForEveryone(roomId, first);
        var said = Retry.WhileFalse(() => QuoteText(app).Contains("This message was deleted"), TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(250)).Result;
        Assert.True(said, "The quote never said its message was deleted.");
        Assert.False(Quote(app).IsEnabled);
        app.Shot("04-deleted-quote");
    }
}
