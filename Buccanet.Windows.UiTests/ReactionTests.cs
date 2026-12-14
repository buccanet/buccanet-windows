using FlaUI.Core.AutomationElements;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Wave 2 reactions and the message menu on screen: edit offered on the person's own messages only, pills in the order
/// each emoji came, the same emoji taking a reaction back, another replacing it, Escape closing the menu, and the
/// sheet of who reacted following changes and taking the person's own back.
/// </summary>
public sealed class ReactionTests
{
    private const string Hello = "Hello from Windows";

    [Fact]
    public async Task ReactingAndTheMenu()
    {
        using var scene = await Scene.StartAsync("rx-");
        var app = scene.App;
        var grace = scene.Grace;
        await grace.Client.QueueText(scene.RoomId, "Grace's words");
        EditOnlyOwn(app);
        var helloId = await grace.MessageIdAsync(scene.RoomId, Hello);
        await grace.Client.React(scene.RoomId, helloId, "🎉");
        app.WaitNamed("reaction", "🎉", "1");
        OrderAndTakingBack(app);
        await SheetAsync(app, grace, scene.RoomId, helloId);
        Catalogue(app);
    }

    /// <summary>More opens the whole catalogue; a French name typed without its accent finds the heart.</summary>
    private static void Catalogue(AppRun app)
    {
        Menu(app, HelloBubble(app));
        app.MouseClick("react-more");
        app.Type("emoji-search", "coeur");
        app.Find("emoji-cell", e => AppRun.NameOf(e).StartsWith("❤"));
        app.Shot("06-catalogue");
        app.ClickItem("emoji-cell", e => AppRun.NameOf(e).StartsWith("❤"));
        app.WaitNamed("reaction", "❤", "1");
    }

    private static AutomationElement HelloBubble(AppRun app) => app.WaitNamed("message", Hello);

    private static void Menu(AppRun app, AutomationElement bubble)
    {
        app.ContextMenu(bubble);
        app.Find("react-1");
    }

    /// <summary>Grace's message offers no edit; the person's own does. Escape closes the menu.</summary>
    private static void EditOnlyOwn(AppRun app)
    {
        Menu(app, app.WaitNamed("message", "Grace's words"));
        Assert.Null(app.TryFind("action-edit"));
        app.Shot("01-menu-other");
        app.Press(VirtualKeyShort.ESCAPE);
        app.Gone("react-1");
        Menu(app, HelloBubble(app));
        app.Find("action-edit");
        app.Press(VirtualKeyShort.ESCAPE);
        app.Gone("react-1");
    }

    /// <summary>Pills keep the order each emoji came; the same emoji takes the reaction back, another replaces it.</summary>
    private static void OrderAndTakingBack(AppRun app)
    {
        Menu(app, HelloBubble(app));
        app.Click("react-1");
        app.Gone("react-1");
        app.WaitNamed("reaction", "👍", "1");
        var pills = HelloBubble(app).FindAllDescendants(cf => cf.ByAutomationId("reaction")).Select(AppRun.NameOf).ToList();
        Assert.Equal(2, pills.Count);
        Assert.Contains("🎉", pills[0]);
        Assert.Contains("👍", pills[1]);
        app.Shot("02-two-pills");
        Menu(app, HelloBubble(app));
        app.WaitNamed("react-1", "Take back");
        app.Click("react-1");
        app.Gone("reaction", e => AppRun.NameOf(e).Contains("👍"));
        Menu(app, HelloBubble(app));
        app.Click("react-1");
        app.WaitNamed("reaction", "👍", "1");
        Menu(app, HelloBubble(app));
        app.Click("react-2");
        app.WaitNamed("reaction", "❤️", "1");
        app.Gone("reaction", e => AppRun.NameOf(e).Contains("👍"));
        app.Shot("03-replaced");
    }

    /// <summary>A pill opens who reacted; Grace's change shows while it is open; the person's line takes theirs back.</summary>
    private static async Task SheetAsync(AppRun app, SecondDevice grace, string roomId, string helloId)
    {
        app.Click("reaction", e => AppRun.NameOf(e).Contains("🎉"));
        app.WaitText("🎉", "Grace Hopper");
        app.Find("reaction-mine");
        app.Shot("04-sheet");
        await grace.Client.React(roomId, helloId, "😮");
        app.WaitText("😮", "Grace Hopper");
        app.Shot("05-sheet-live");
        app.Click("reaction-mine");
        app.Gone("reaction-mine");
        app.Click("CloseButton");
        app.Gone("reaction", e => AppRun.NameOf(e).Contains("❤️"));
        app.WaitNamed("reaction", "😮", "1");
    }
}
