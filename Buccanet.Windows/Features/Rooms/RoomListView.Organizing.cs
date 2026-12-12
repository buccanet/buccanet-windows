using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Lock;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>Filters, the archive, lists and the actions on one room, all applied on every device of the person.</summary>
public sealed partial class RoomListView
{
    private RoomFilter _filter = RoomFilter.All;
    private bool _archive;
    private string _chipsShown = "";

    private void ShowChips()
    {
        var lists = Session.Rooms.Lists;
        if (_filter.Kind == FilterKind.List && lists.All(list => list.Id != _filter.ListId)) _filter = RoomFilter.All;
        var shown = string.Join('|', lists.Select(list => list.Id + list.Name)) + _filter + _archive;
        if (shown == _chipsShown) return;
        _chipsShown = shown;
        FilterChips.Children.Clear();
        AddChip(Strings.Get("FilterAll"), RoomFilter.All, null);
        AddChip(Strings.Get("FilterUnread"), RoomFilter.Unread, null);
        AddChip(Strings.Get("FilterGroups"), RoomFilter.Groups, null);
        foreach (var list in lists) AddChip(list.Name, RoomFilter.ForList(list.Id), list);
        var add = new Button { Content = new FontIcon { Glyph = Glyphs.Add, FontSize = 12 }, Style = (Style)Application.Current.Resources["IconButtonStyle"] };
        ToolTipService.SetToolTip(add, Strings.Get("NewList"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(add, Strings.Get("NewList"));
        add.Click += async (_, _) => await CreateListAsync(null);
        FilterChips.Children.Add(add);
        FilterScroller.Visibility = _archive ? Visibility.Collapsed : Visibility.Visible;
    }

    private void AddChip(string label, RoomFilter filter, ChatList? list)
    {
        var chip = new ToggleButton { Content = label, IsChecked = _filter == filter, Style = (Style)Application.Current.Resources["ChipStyle"] };
        chip.Click += (_, _) =>
        {
            _filter = filter;
            _chipsShown = "";
            Sync();
        };
        if (list is not null) chip.ContextFlyout = ListMenu(list);
        FilterChips.Children.Add(chip);
    }

    private MenuFlyout ListMenu(ChatList list)
    {
        var menu = new MenuFlyout();
        menu.Items.Add(Item(Strings.Get("RenameList"), Glyphs.Edit, async () =>
        {
            var name = await Dialogs.Prompt(XamlRoot, Strings.Get("RenameList"), Strings.Get("ListName"), Strings.Get("Save"), list.Name);
            if (name is not null) await Session.Client.RenameList(list.Id, name);
        }));
        menu.Items.Add(Item(Strings.Get("DeleteList"), Glyphs.Delete, async () =>
        {
            var body = Strings.Format("DeleteListBody", list.Name);
            if (await Dialogs.Ask(XamlRoot, Strings.Get("DeleteList"), body, Strings.Get("Delete"), destructive: true)) await Session.Client.DeleteList(list.Id);
        }));
        return menu;
    }

    private async Task<ChatList?> CreateListAsync(RoomInfo? room)
    {
        var name = await Dialogs.Prompt(XamlRoot, Strings.Get("NewList"), Strings.Get("ListName"), Strings.Get("Create"));
        if (name is null) return null;
        try
        {
            var list = await Session.Client.CreateList(name);
            if (room is not null) await Session.Client.SetRoomLists(room.RoomId, [.. room.Lists, list.Id]);
            return list;
        }
        catch (Exception error)
        {
            _context!.ShowNotice(Strings.Failure(error));
            return null;
        }
    }

    private void ShowArchivedEntry()
    {
        var archived = RoomFilter.ArchivedCount(Session.Rooms.All);
        ArchivedEntry.Visibility = _archive || archived > 0 ? Visibility.Visible : Visibility.Collapsed;
        ArchivedGlyph.Glyph = _archive ? Glyphs.Previous : Glyphs.Archive;
        ArchivedLabel.Text = _archive ? Strings.Get("BackToRooms") : Strings.Format("ArchivedCount", archived);
    }

    private void OnArchivedEntry(object sender, RoutedEventArgs e)
    {
        ShowArchive(!_archive);
        ArchiveShown?.Invoke(_archive);
    }

    /// <summary>The list moved between the main rooms and the archive from its own entry.</summary>
    public event Action<bool>? ArchiveShown;

    private MenuFlyout RoomMenu(SelectorItem container)
    {
        var menu = new MenuFlyout();
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            if (container.Content is RoomItem item) FillRoomMenu(menu, Session.Rooms.Find(item.Id) ?? item.Room);
        };
        return menu;
    }

    private void FillRoomMenu(MenuFlyout menu, RoomInfo room)
    {
        var client = Session.Client;
        var id = room.RoomId;
        var pinned = room.PinnedAtMs is not null;
        menu.Items.Add(Item(Strings.Get(pinned ? "UnpinRoom" : "PinRoom"), pinned ? Glyphs.Unpin : Glyphs.Pin, () => client.SetRoomPinned(id, !pinned)));
        menu.Items.Add(Item(Strings.Get(room.Archived ? "UnarchiveRoom" : "ArchiveRoom"), Glyphs.Archive, () => client.SetArchived(id, !room.Archived)));
        var unread = RoomFilter.IsUnread(room);
        menu.Items.Add(Item(Strings.Get(unread ? "MarkRead" : "MarkUnread"), unread ? Glyphs.MarkRead : Glyphs.MarkUnread, async () =>
        {
            await client.SetMarkedUnread(id, !unread);
            if (unread && room.LastSeq > 0) await client.MarkRead(id, room.LastSeq);
        }));
        menu.Items.Add(NotificationsMenu(room));
        menu.Items.Add(ListsMenu(room));
        menu.Items.Add(Item(Strings.Get(room.Locked ? "UnlockRoom" : "LockRoom"), room.Locked ? Glyphs.Unlock : Glyphs.Lock, async () =>
        {
            if (await ChatLock.VerifyAsync(_context!, room.Locked ? "LockReasonUnlock" : "LockReasonLock")) await client.SetRoomLocked(id, !room.Locked);
        }));
    }

    private MenuFlyoutSubItem NotificationsMenu(RoomInfo room)
    {
        var sub = new MenuFlyoutSubItem { Text = Strings.Get("Notifications"), Icon = new FontIcon { Glyph = Glyphs.Bell } };
        foreach (var level in NotificationLevels.All)
        {
            var choice = new RadioMenuFlyoutItem { Text = NotificationLevels.Label(level), GroupName = "notifications", IsChecked = room.Notifications == level };
            choice.Click += (_, _) => _context!.Try(() => Session.Client.SetRoomNotifications(room.RoomId, level));
            sub.Items.Add(choice);
        }
        return sub;
    }

    private MenuFlyoutSubItem ListsMenu(RoomInfo room)
    {
        var sub = new MenuFlyoutSubItem { Text = Strings.Get("AddToList"), Icon = new FontIcon { Glyph = Glyphs.List } };
        foreach (var list in Session.Rooms.Lists)
        {
            var member = room.Lists.Contains(list.Id);
            var toggle = new ToggleMenuFlyoutItem { Text = list.Name, IsChecked = member };
            var lists = member ? room.Lists.Where(other => other != list.Id).ToArray() : [.. room.Lists, list.Id];
            toggle.Click += (_, _) => _context!.Try(() => Session.Client.SetRoomLists(room.RoomId, lists));
            sub.Items.Add(toggle);
        }
        if (sub.Items.Count > 0) sub.Items.Add(new MenuFlyoutSeparator());
        var create = new MenuFlyoutItem { Text = Strings.Get("NewListEllipsis") };
        create.Click += async (_, _) => await CreateListAsync(room);
        sub.Items.Add(create);
        return sub;
    }

    private MenuFlyoutItem Item(string text, string glyph, Func<Task> action)
    {
        var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
        item.Click += (_, _) => _context!.Try(action);
        return item;
    }
}
