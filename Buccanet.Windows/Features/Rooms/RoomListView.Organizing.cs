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
        AddChip(Strings.Get("FilterAll"), RoomFilter.All, null, "filter-all");
        AddChip(Strings.Get("FilterUnread"), RoomFilter.Unread, null, "filter-unread");
        AddChip(Strings.Get("FilterGroups"), RoomFilter.Groups, null, "filter-groups");
        foreach (var list in lists) AddChip(list.Name, RoomFilter.ForList(list.Id), list, "filter-list");
        var add = new Button { Content = new FontIcon { Glyph = Glyphs.Add, FontSize = 12 }, Style = (Style)Application.Current.Resources["IconButtonStyle"] };
        ToolTipService.SetToolTip(add, Strings.Get("NewList"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(add, Strings.Get("NewList"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(add, "new-list");
        add.Click += async (_, _) => await CreateListAsync(null);
        FilterChips.Children.Add(add);
        FilterScroller.Visibility = _archive ? Visibility.Collapsed : Visibility.Visible;
    }

    private void AddChip(string label, RoomFilter filter, ChatList? list, string automationId)
    {
        var chip = Chips.Choice(label, _filter == filter, () =>
        {
            _filter = filter;
            _chipsShown = "";
            Sync();
        });
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(chip, automationId);
        if (list is not null) chip.ContextFlyout = ListMenu(list);
        FilterChips.Children.Add(chip);
    }

    private MenuFlyout ListMenu(ChatList list)
    {
        var menu = new MenuFlyout();
        menu.Items.Add(Item("RenameList", Glyphs.Edit, async () =>
        {
            var name = await Dialogs.Prompt(XamlRoot, Strings.Get("RenameList"), Strings.Get("ListName"), Strings.Get("Save"), list.Name);
            if (name is not null) await Session.Client.RenameList(list.Id, name);
        }));
        menu.Items.Add(Item("DeleteList", Glyphs.Delete, async () =>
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
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(ArchivedEntry, ArchivedLabel.Text);
    }

    /// <summary>Each room this device asked to join and waits for, above the list, until it arrives or is turned down.</summary>
    private void ShowWaiting()
    {
        WaitingRows.Children.Clear();
        foreach (var waiting in Session.Waiting) WaitingRows.Children.Add(WaitingRow(waiting));
        WaitingRows.Visibility = Session.Waiting.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static StackPanel WaitingRow(Buccanet.Sdk.JoinPending waiting)
    {
        var name = waiting.Title ?? Strings.Get("JoinUnnamedGroup");
        var title = new TextBlock { Text = name, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextTrimming = TextTrimming.CharacterEllipsis };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(title, "waiting-join");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(title, $"{name}, {Strings.Get("JoinWaiting")}");
        var detail = new TextBlock { Text = Strings.Get("JoinWaiting"), Style = (Style)Application.Current.Resources["MetaTextStyle"], TextWrapping = TextWrapping.Wrap };
        return new StackPanel { Children = { title, detail } };
    }

    /// <summary>Invitations waiting for an answer show above the list with their count, until each is answered.</summary>
    private void ShowInvitationsEntry()
    {
        var count = Session.Invitations.Count;
        InvitationsEntry.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        InvitationsLabel.Text = Strings.Get("Invitations");
        InvitationsBadge.Value = count;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(InvitationsEntry, Strings.Plural("Invitations", count, count));
    }

    private async void OnInvitationsEntry(object sender, RoutedEventArgs e)
    {
        if (_context is not null) await InvitationsDialog.ShowAsync(_context, XamlRoot);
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
        menu.Items.Add(Item(pinned ? "UnpinRoom" : "PinRoom", pinned ? Glyphs.Unpin : Glyphs.Pin, () => client.SetRoomPinned(id, !pinned)));
        menu.Items.Add(Item(room.Archived ? "UnarchiveRoom" : "ArchiveRoom", Glyphs.Archive, () => client.SetArchived(id, !room.Archived)));
        var unread = RoomFilter.IsUnread(room);
        menu.Items.Add(Item(unread ? "MarkRead" : "MarkUnread", unread ? Glyphs.MarkRead : Glyphs.MarkUnread, async () =>
        {
            await client.SetMarkedUnread(id, !unread);
            if (unread && room.LastSeq > 0) await client.MarkRead(id, room.LastSeq);
        }));
        menu.Items.Add(NotificationsMenu(room));
        menu.Items.Add(ListsMenu(room));
        menu.Items.Add(Item(room.Locked ? "UnlockRoom" : "LockRoom", room.Locked ? Glyphs.Unlock : Glyphs.Lock, async () =>
        {
            if (await ChatLock.VerifyAsync(_context!, room.Locked ? "LockReasonUnlock" : "LockReasonLock")) await client.SetRoomLocked(id, !room.Locked);
        }));
    }

    private MenuFlyoutSubItem NotificationsMenu(RoomInfo room)
    {
        var sub = new MenuFlyoutSubItem { Text = Strings.Get("Notifications"), Icon = new FontIcon { Glyph = Glyphs.Bell } };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(sub, "Notifications");
        foreach (var level in NotificationLevels.All)
        {
            var choice = new RadioMenuFlyoutItem { Text = NotificationLevels.Label(level), GroupName = "notifications", IsChecked = room.Notifications == level };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(choice, "notify-" + level);
            choice.Click += (_, _) => _context!.Try(() => Session.Client.SetRoomNotifications(room.RoomId, level));
            sub.Items.Add(choice);
        }
        return sub;
    }

    private MenuFlyoutSubItem ListsMenu(RoomInfo room)
    {
        var sub = new MenuFlyoutSubItem { Text = Strings.Get("AddToList"), Icon = new FontIcon { Glyph = Glyphs.List } };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(sub, "AddToList");
        foreach (var list in Session.Rooms.Lists)
        {
            var member = room.Lists.Contains(list.Id);
            var toggle = new ToggleMenuFlyoutItem { Text = list.Name, IsChecked = member };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle, "list-toggle");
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

    private MenuFlyoutItem Item(string key, string glyph, Func<Task> action)
    {
        var item = new MenuFlyoutItem { Text = Strings.Get(key), Icon = new FontIcon { Glyph = glyph } };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(item, key);
        item.Click += (_, _) => _context!.Try(action);
        return item;
    }
}
