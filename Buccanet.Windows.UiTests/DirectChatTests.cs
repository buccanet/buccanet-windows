using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// A direct chat on screen, worded as a chat: Contact info with Grace's profile, safety number, Report and Block,
/// the lock of this chat and disappearing messages, without members or admin marks; no @ picker; search in this chat;
/// Grace leaving and a new chat with her; and Delete chat behind a confirmation.
/// </summary>
public sealed class DirectChatTests
{
    [Fact]
    public async Task ADirectChat()
    {
        using var scene = await Scene.StartAsync("dc-");
        var app = scene.App;
        Steps.OpenChatWithGrace(app);
        await scene.Grace.DirectWithAsync("Ada Lovelace");
        ContactInfo(app);
        NoMentionsAndChatSearch(app);
        await GraceLeavesAsync(app, scene.Grace);
        DeleteChat(app);
    }

    private static void ContactInfo(AppRun app)
    {
        app.WaitNamed("room-info", "Contact info");
        app.Click("room-info");
        app.WaitNamed("contact-info-name", "Grace Hopper");
        app.Find("safety-number");
        app.Find("MemberReport");
        app.Find("MemberBlock");
        app.WaitNamed("room-lock", "Lock this chat");
        app.Find("ChatDelete");
        Assert.Null(app.TryFind("member"));
        Assert.Null(app.TryFind("MemberMakeAdmin"));
        Assert.Null(app.TryFind("who-writes"));
        app.Shot("01-contact-info");
        app.Choose("disappearing-choice", "24 hours");
        app.Click("CloseButton");
        app.WaitNamed("timeline-note", "disappear", "24 hours");
        app.Shot("02-disappearing");
    }

    /// <summary>An @ in a direct chat opens no picker, and the search is worded for a chat.</summary>
    private static void NoMentionsAndChatSearch(AppRun app)
    {
        app.Keys("composer", "@G");
        Thread.Sleep(1000);
        Assert.Null(app.TryFind("mentions"));
        app.Type("composer", "");
        app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
        app.WaitNamed("room-search", "Search in this chat");
        app.Shot("03-chat-search");
        app.Press(VirtualKeyShort.ESCAPE);
    }

    /// <summary>
    /// Grace deletes the chat on her side: the person reads that she left, the composer gives way to the notice, and
    /// New chat opens a fresh chat with her.
    /// </summary>
    private static async Task GraceLeavesAsync(AppRun app, SecondDevice grace)
    {
        var direct = await grace.DirectWithAsync("Ada Lovelace");
        await grace.Client.LeaveRoom(direct);
        app.WaitNamed("timeline-note", "Grace Hopper left");
        app.WaitNamed("peer-left", "Grace Hopper left this chat");
        Assert.Null(app.TryFind("composer"));
        app.Shot("04a-peer-left");
        app.Click("peer-left-new-chat");
        app.Gone("peer-left");
        app.WaitNamed("room-title", "Grace Hopper");
        app.Find("composer");
        app.Shot("04b-new-chat");
    }

    /// <summary>Delete chat says the chat and its messages go from this device, then the chat leaves the list.</summary>
    private static void DeleteChat(AppRun app)
    {
        app.Click("room-info");
        app.Click("ChatDelete");
        app.WaitText("The chat and its messages go from this device");
        app.Shot("04-delete-confirm");
        var before = app.Window.FindAllDescendants(cf => cf.ByAutomationId("room")).Count(e => AppRun.NameOf(e).StartsWith("Grace Hopper"));
        app.Click("PrimaryButton");
        Assert.True(FlaUI.Core.Tools.Retry.WhileFalse(
            () => app.Window.FindAllDescendants(cf => cf.ByAutomationId("room")).Count(e => AppRun.NameOf(e).StartsWith("Grace Hopper")) == before - 1,
            TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(250)).Result, "The chat stayed in the list.");
        app.Shot("05-chat-deleted");
    }
}
