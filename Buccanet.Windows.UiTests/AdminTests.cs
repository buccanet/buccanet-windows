using FlaUI.Core.Tools;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Wave 5 roles and room settings on screen: a member's sheet from the members list, an admin made and dismissed with
/// the badge and the system lines following, the person renaming, describing and giving the room a photo, and the
/// lines a fellow admin's changes post in the room, history for new members, and removing a member.
/// </summary>
public sealed class AdminTests
{
    private const string Grace = "Grace Hopper";

    [Fact]
    public async Task RolesAndSettings()
    {
        using var scene = await Scene.StartAsync("ad-");
        var app = scene.App;
        MakeAdmin(app);
        OwnSettings(app, scene.Data);
        await FellowAdminAsync(app, scene.Grace, scene.RoomId);
        DismissAdmin(app);
        ShareHistory(app);
        RemoveGrace(app);
    }

    private static void OpenGrace(AppRun app)
    {
        app.Click("room-info");
        app.Click("member", e => AppRun.NameOf(e).Contains(Grace));
        app.Find("safety-number");
    }

    /// <summary>Grace made admin from her sheet: the line in the room and the badge in the members list.</summary>
    private static void MakeAdmin(AppRun app)
    {
        OpenGrace(app);
        app.Find("MemberMakeAdmin");
        app.Shot("01-member-sheet");
        app.Click("MemberMakeAdmin");
        app.Click("CloseButton");
        app.WaitNamed("timeline-note", Grace, "is now an admin");
        app.Click("room-info");
        app.WaitNamed("member", Grace, "admin");
        app.Shot("02-admin-badge");
        app.Click("CloseButton");
    }

    /// <summary>The person renames the room, describes it and gives it a photo from room details; each change posts its line.</summary>
    private static void OwnSettings(AppRun app, string folder)
    {
        app.Click("room-info");
        app.Type("room-name-field", "Launch plan two");
        app.Type("room-description-field", "Where the launch is planned");
        app.Click("Save");
        app.WaitNamed("room-title", "Launch plan two");
        app.Click("RoomPhotoChange");
        app.PickFile(TestFiles.Picture(folder, "room-photo.bmp", 60));
        app.Shot("03-room-settings");
        app.Click("CloseButton");
        app.WaitNamed("room", "Launch plan two");
        app.WaitNamed("timeline-note", "The room is now called Launch plan two");
        app.WaitNamed("timeline-note", "The description changed");
        app.WaitNamed("timeline-note", "The room photo changed");
        app.Shot("03b-own-setting-lines");
    }

    /// <summary>Grace, now an admin, renames, describes and changes the photo: each change posts its line here.</summary>
    private static async Task FellowAdminAsync(AppRun app, SecondDevice grace, string roomId)
    {
        await grace.AdminOfAsync(roomId);
        await grace.Client.RenameRoom(roomId, "Launch plan three");
        await grace.Client.SetRoomDescription(roomId, "Grace's plan");
        await grace.Client.SetRoomPhoto(roomId, TestFiles.Pixel);
        app.WaitNamed("timeline-note", "The room is now called Launch plan three");
        app.WaitNamed("room-title", "Launch plan three");
        Assert.True(Retry.WhileFalse(() => Lines(app, "The description changed") == 2 && Lines(app, "The room photo changed") == 2, TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(250)).Result);
        app.Shot("04-setting-lines");
    }

    /// <summary>The admin turns history for new members one way, then back: each change posts its line.</summary>
    private static void ShareHistory(AppRun app)
    {
        app.Click("room-info");
        app.Click("share-history");
        app.Click("CloseButton");
        app.Click("room-info");
        app.Click("share-history");
        app.Click("CloseButton");
        app.WaitNamed("timeline-note", "New members receive earlier messages");
        app.WaitNamed("timeline-note", "New members no longer receive earlier messages");
        app.Shot("06-history-lines");
    }

    /// <summary>
    /// The admin removes Grace from her sheet, after a confirmation that says what happens: the room says she left and
    /// the members list no longer has her.
    /// </summary>
    private static void RemoveGrace(AppRun app)
    {
        OpenGrace(app);
        app.Click("MemberRemove");
        app.WaitText("Grace Hopper");
        app.Shot("07-remove-confirm");
        app.Click("PrimaryButton");
        app.WaitNamed("timeline-note", "Grace Hopper left");
        app.Click("room-info");
        app.Find("member", e => AppRun.NameOf(e).Contains("Ada"));
        Assert.Null(app.TryFind("member", e => AppRun.NameOf(e).Contains(Grace)));
        app.Shot("08-grace-removed");
        app.Click("CloseButton");
    }

    /// <summary>How many system lines in view read exactly this.</summary>
    private static int Lines(AppRun app, string text) =>
        app.Window.FindAllDescendants(cf => cf.ByAutomationId("timeline-note")).Count(e => AppRun.NameOf(e) == text);

    /// <summary>Dismissed, Grace loses the badge and the room says so.</summary>
    private static void DismissAdmin(AppRun app)
    {
        OpenGrace(app);
        app.Click("MemberDismissAdmin");
        app.Click("CloseButton");
        app.WaitNamed("timeline-note", Grace, "no longer an admin");
        app.Click("room-info");
        app.Find("member", e => AppRun.NameOf(e) == Grace);
        app.Shot("05-admin-dismissed");
        app.Click("CloseButton");
    }
}
