using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// A long room list, on screen: thirty rooms Grace invites the person to, a room chosen far down the list, and the
/// list keeping its scroll and its selection across a visit to the archive.
/// </summary>
public sealed class ListTests
{
    private const int Count = 30;

    [Fact]
    public async Task ALongList()
    {
        using var scene = await Scene.StartAsync("ls-");
        var app = scene.App;
        AddGraceAsContact(app);
        var ada = await scene.Grace.PersonIdAsync(scene.RoomId, "Ada Lovelace");
        for (var i = 1; i <= Count; i++)
        {
            var room = await scene.Grace.Client.CreateRoom($"Room {i:00}", Buccanet.Sdk.BuccanetFfiMethods.DefaultRoomPolicy());
            await scene.Grace.Client.InviteContacts(room.RoomId, [ada]);
            await scene.Grace.ApproveAllAsync(room.RoomId);
        }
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

    private static bool Selected(AutomationElement row)
    {
        var item = row;
        while (!item.Patterns.SelectionItem.IsSupported && item.Parent is { } parent) item = parent;
        return item.Patterns.SelectionItem.Pattern.IsSelected.Value;
    }

    /// <summary>The person adds Grace from the banner of a direct chat with her, so her invitations open at once.</summary>
    private static void AddGraceAsContact(AppRun app)
    {
        app.Click("room-info");
        app.Click("member", e => AppRun.NameOf(e).Contains("Grace"));
        app.Click("MemberMessage");
        app.Click("stranger-add");
        app.Gone("stranger-add");
        app.WaitNamed("room-status", "online");
        app.Shot("00-online");
    }
}
