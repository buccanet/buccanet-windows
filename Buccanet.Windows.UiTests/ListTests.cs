using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// A long room list, on screen: sixteen rooms of Grace the person joins from her links, a room chosen far down the
/// list, and the list keeping its scroll and its selection across a visit to the archive.
/// </summary>
public sealed class ListTests
{
    private const int Count = 16;

    [Fact]
    public async Task ALongList()
    {
        using var scene = await Scene.StartAsync("ls-");
        var app = scene.App;
        await AddGraceAsContactAsync(app, scene.Grace);
        for (var i = 1; i <= Count; i++) await JoinAsync(app, scene.Grace, $"Room {i:00}");
        await InvitedAsContactAsync(app, scene);
        app.Find("room", e => AppRun.NameOf(e).Contains($"Room {Count:00}"));
        app.Find("rooms").Patterns.Scroll.Pattern.SetScrollPercent(-1, 100);
        var chosen = app.Find("room", e => AppRun.NameOf(e).Contains("Room 02"));
        app.Select("room", e => AppRun.NameOf(e).Contains("Room 02"));
        app.WaitNamed("room-title", "Room 02");
        var top = chosen.BoundingRectangle.Top;
        app.Shot("01-far-down");
        app.Select("nav-archived");
        app.Select("nav-rooms");
        var again = app.Find("room", e => AppRun.NameOf(e).Contains("Room 02"));
        Assert.True(Retry.WhileFalse(() => Math.Abs(again.BoundingRectangle.Top - top) <= 2, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result);
        Assert.True(Selected(again));
        app.Shot("02-kept");
    }

    /// <summary>
    /// Grace, now a contact, invites the person to one more room: the core joins it at once and Grace's device lets
    /// the person in by itself, with no answer from either.
    /// </summary>
    private static async Task InvitedAsContactAsync(AppRun app, Scene scene)
    {
        var ada = await scene.Grace.PersonIdAsync(scene.RoomId, "Ada Lovelace");
        var room = await scene.Grace.Client.CreateRoom("Contact room", Buccanet.Sdk.BuccanetFfiMethods.DefaultRoomPolicy());
        await scene.Grace.Client.InviteContacts(room.RoomId, [ada]);
        app.Find("room", e => AppRun.NameOf(e).Contains("Contact room"));
        Assert.Null(app.TryFind("invitations"));
    }

    /// <summary>Grace makes a room and its link; the person joins from the link and Grace lets them in.</summary>
    private static async Task JoinAsync(AppRun app, SecondDevice grace, string title)
    {
        var room = await grace.Client.CreateRoom(title, Buccanet.Sdk.BuccanetFfiMethods.DefaultRoomPolicy());
        var link = await grace.Client.CreateInvite(room.RoomId);
        app.Click("join");
        app.Type("join-link", link);
        app.WaitNamed("join-name", title);
        app.Click("PrimaryButton");
        await grace.ApproveAllAsync(room.RoomId);
        app.Find("room", e => AppRun.NameOf(e).Contains(title));
    }

    private static bool Selected(AutomationElement row)
    {
        var item = row;
        while (!item.Patterns.SelectionItem.IsSupported && item.Parent is { } parent) item = parent;
        return item.Patterns.SelectionItem.Pattern.IsSelected.Value;
    }

    /// <summary>
    /// The person adds Grace from the banner of a direct chat with her, so her invitations open at once; once Grace
    /// takes the chat, she shows online there.
    /// </summary>
    private static async Task AddGraceAsContactAsync(AppRun app, SecondDevice grace)
    {
        Steps.OpenChatWithGrace(app);
        app.Click("stranger-add");
        app.Gone("stranger-add");
        await grace.DirectWithAsync("Ada Lovelace");
        // Grace's presence reaches the chat once her device shares it there after joining, which can take a while.
        app.Find("room-status", e => AppRun.NameOf(e).Contains("online"), TimeSpan.FromSeconds(90));
        app.Shot("00-online");
    }
}
