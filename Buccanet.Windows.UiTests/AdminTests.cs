using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Wave 5 roles and room settings on screen: a member's sheet from the members list, an admin made and dismissed with
/// the badge and the system lines following, and the admin renaming, describing and giving the room a photo.
/// </summary>
public sealed class AdminTests
{
    private const string Grace = "Grace Hopper";

    [Fact]
    public async Task RolesAndSettings()
    {
        using var scene = await Scene.StartAsync("ad-");
        var app = scene.App;
        Roles(app);
        Settings(app, scene.Data);
    }

    private static void OpenGrace(AppRun app)
    {
        app.Click("room-info");
        app.Click("member", e => AppRun.NameOf(e).Contains(Grace));
        app.Find("safety-number");
    }

    /// <summary>Grace made admin shows the badge and the line; dismissed, both say so.</summary>
    private static void Roles(AppRun app)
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
        OpenGrace(app);
        app.Click("MemberDismissAdmin");
        app.Click("CloseButton");
        app.WaitNamed("timeline-note", Grace, "no longer an admin");
        app.Click("room-info");
        app.Find("member", e => AppRun.NameOf(e) == Grace);
        app.Shot("03-admin-dismissed");
        app.Click("CloseButton");
    }

    /// <summary>The admin renames the room, describes it and gives it a photo; each change posts its line.</summary>
    private static void Settings(AppRun app, string folder)
    {
        app.Click("room-info");
        app.Type("room-name-field", "Launch plan two");
        app.Type("room-description-field", "Where the launch is planned");
        app.Click("Save");
        app.WaitNamed("room-title", "Launch plan two");
        app.Click("RoomPhotoChange");
        app.PickFile(TestFiles.Picture(folder, "room-photo.bmp", 60));
        app.Shot("04-room-settings");
        app.Click("CloseButton");
        app.WaitNamed("timeline-note", "The room is now called Launch plan two");
        app.WaitNamed("timeline-note", "The description changed");
        app.WaitNamed("timeline-note", "The room photo changed");
        app.Shot("05-setting-lines");
    }
}
