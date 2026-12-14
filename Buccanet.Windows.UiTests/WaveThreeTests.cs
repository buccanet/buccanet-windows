using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>Wave 3 on screen: the room menu, unread marks, lists and filters, notification levels and defaults, the
/// archive and its destination, and search inside a room.</summary>
public sealed class WaveThreeTests
{
    private static bool IsRoom(FlaUI.Core.AutomationElements.AutomationElement e) => AppRun.NameOf(e).Contains(Steps.Room);

    [Fact]
    public async Task OrganisingAndFinding()
    {
        using var scene = await Scene.StartAsync("w3-");
        var app = scene.App;
        Steps.CreateGroup(app, "Other room");
        PinAndMarks(app);
        ListsAndFilters(app);
        Steps.OpenRoom(app);
        Notifications(app);
        Archive(app);
        KeptAcrossDestinations(app);
        SearchInRoom(app);
    }

    /// <summary>Search text typed in the list is still there after a visit to the archive and back.</summary>
    private static void KeptAcrossDestinations(AppRun app)
    {
        app.Type("search", "Launch");
        app.Select("nav-archived");
        app.Select("nav-rooms");
        Assert.Equal("Launch", app.Value("search"));
        app.Shot("09-search-kept");
        app.Type("search", "");
    }

    private static void RoomMenu(AppRun app, string item)
    {
        app.ContextMenuOnItem("room", IsRoom);
        app.Click(item);
    }

    private static void PinAndMarks(AppRun app)
    {
        RoomMenu(app, "PinRoom");
        app.WaitNamed("room", Steps.Room, "pinned");
        RoomMenu(app, "MarkUnread");
        app.WaitNamed("room", Steps.Room, "marked unread");
        app.Shot("01-pinned-unread");
        RoomMenu(app, "MarkRead");
        app.Gone("room", e => IsRoom(e) && AppRun.NameOf(e).Contains("marked unread"));
    }

    /// <summary>A list made from the chips, the room added to it from its menu, and the chips filtering.</summary>
    private static void ListsAndFilters(AppRun app)
    {
        app.Click("new-list");
        app.Type("prompt-text", "Work");
        app.Click("PrimaryButton");
        app.WaitNamed("filter-list", "Work");
        app.ContextMenuOnItem("room", IsRoom);
        app.Expand("AddToList");
        app.Click("list-toggle", e => AppRun.NameOf(e).Contains("Work"));
        app.Click("filter-list");
        app.Find("room", IsRoom);
        app.Shot("02-list-filter");
        app.Click("filter-unread");
        app.Gone("room", IsRoom);
        app.Shot("03-unread-filter");
        app.Click("filter-all");
        app.Find("room", IsRoom);
    }

    /// <summary>A room set off shows muted, and goes back to the default from its details; the defaults open in settings.</summary>
    private static void Notifications(AppRun app)
    {
        app.ContextMenuOnItem("room", IsRoom);
        app.Expand("Notifications");
        app.Click("notify-Mentions");
        app.WaitNamed("room", Steps.Room, "mentions only");
        app.Find("room-mentions-only");
        app.Shot("04a-mentions-only");
        app.ContextMenuOnItem("room", IsRoom);
        app.Expand("Notifications");
        app.Click("notify-Off");
        app.WaitNamed("room", Steps.Room, "muted");
        app.Shot("04-muted");
        app.Click("room-info");
        app.Click("NotifyUseDefault");
        app.Click("CloseButton");
        app.Gone("room", e => IsRoom(e) && AppRun.NameOf(e).Contains("muted"));
        app.Click("more");
        app.Click("menu-settings");
        app.Click("settings-Notifications");
        app.Find("PrimaryButton");
        app.Shot("05-notification-defaults");
        app.Click("PrimaryButton");
    }

    private static void Archive(AppRun app)
    {
        RoomMenu(app, "ArchiveRoom");
        app.Gone("room", IsRoom);
        app.WaitNamed("archived", "1");
        app.Shot("06-archived-entry");
        app.Select("nav-archived");
        app.Find("room", IsRoom);
        app.Shot("07-archive");
        RoomMenu(app, "UnarchiveRoom");
        app.Select("nav-rooms");
        app.Find("room", IsRoom);
    }

    private static void SearchInRoom(AppRun app)
    {
        Steps.OpenRoom(app);
        Steps.Send(app, "Hello again");
        app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.SHIFT, VirtualKeyShort.KEY_F);
        app.Type("room-search", "Hello");
        app.Find("room-search-count", e => AppRun.NameOf(e) == "1 of 2");
        app.Click("room-search-previous");
        app.Find("room-search-count", e => AppRun.NameOf(e) == "2 of 2");
        app.Find("DateJump");
        app.Shot("08-room-search");
        app.Press(VirtualKeyShort.ESCAPE);
    }
}
