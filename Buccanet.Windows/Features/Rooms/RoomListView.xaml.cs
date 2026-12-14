using System.Collections.ObjectModel;
using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>
/// The rooms, in the core's order: pinned first, then the most recent. The list is never rebuilt, only brought in
/// line by room id, so its scroll position and selection hold while rooms move and the person comes back from a room.
/// </summary>
public sealed partial class RoomListView : UserControl
{
    private readonly ObservableCollection<RoomItem> _items = new();
    private readonly Dictionary<string, RoomItem> _byId = new();
    private readonly DispatcherQueueTimer _midnight;
    private ShellContext? _context;
    private string? _selectedId;
    private bool _syncing;

    public RoomListView()
    {
        InitializeComponent();
        Rooms.ItemsSource = _items;
        _midnight = DispatcherQueue.CreateTimer();
        _midnight.IsRepeating = false;
        _midnight.Tick += (_, _) => OnMidnight();
        _searchPace = DispatcherQueue.CreateTimer();
        _searchPace.IsRepeating = false;
        _searchPace.Interval = TimeSpan.FromMilliseconds(200);
        _searchPace.Tick += async (_, _) => await SearchAsync();
    }

    /// <summary>The person chose a room, and a message in it when a search result led there.</summary>
    public event Action<string, string?>? RoomChosen;

    private Session Session => _context!.Session;

    public void Attach(ShellContext context)
    {
        if (_context is not null) return;
        _context = context;
        MeLabel.Text = context.Session.Name;
        context.Session.Rooms.Changed += Sync;
        context.Session.InvitationsChanged += ShowInvitationsEntry;
        context.Session.WaitingChanged += ShowWaiting;
        ShowWaiting();
        ShowInvitationsEntry();
        context.Session.VoiceDrafts.Changed += RefreshRows;
        context.Session.ConnectionChanged += ShowConnection;
        ShowConnection();
        Sync();
        ScheduleMidnight();
        BuildMoreMenu();
    }

    private void Sync()
    {
        var wanted = RoomFilter.Visible(Session.Rooms.All, _filter, _archive).Select(Item).ToList();
        _syncing = true;
        KeyedSync.Apply(_items, wanted, item => item.Id);
        Rooms.SelectedItem = _selectedId is not null && _byId.TryGetValue(_selectedId, out var chosen) && _items.Contains(chosen) ? chosen : null;
        _syncing = false;
        RefreshRows();
        ShowChips();
        ShowArchivedEntry();
        EmptyText.Text = Strings.Get(_archive ? "ArchiveEmpty" : _filter == RoomFilter.All ? "RoomsEmpty" : "FilterEmpty");
        EmptyText.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private RoomItem Item(RoomInfo room)
    {
        if (!_byId.TryGetValue(room.RoomId, out var item)) _byId[room.RoomId] = item = new RoomItem(room.RoomId);
        item.Room = room;
        return item;
    }

    private void RefreshRows()
    {
        var now = DateTime.Now;
        foreach (var item in _items)
        {
            if (Rooms.ContainerFromItem(item) is ListViewItem { ContentTemplateRoot: RoomRowView row }) row.Show(item.Room, Session, now);
        }
    }

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Item is not RoomItem item || _context is null) return;
        if (args.ItemContainer.ContentTemplateRoot is RoomRowView row) row.Show(item.Room, Session, DateTime.Now);
        args.ItemContainer.ContextFlyout ??= RoomMenu(args.ItemContainer);
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || Rooms.SelectedItem is not RoomItem item) return;
        Choose(item.Id, null);
    }

    private void Choose(string roomId, string? messageId)
    {
        _selectedId = roomId;
        RoomChosen?.Invoke(roomId, messageId);
    }

    public void ClearSelection()
    {
        _selectedId = null;
        _syncing = true;
        Rooms.SelectedItem = null;
        _syncing = false;
    }

    /// <summary>Selects a room opened from elsewhere, as a search result or a notification.</summary>
    public void Select(string roomId)
    {
        _selectedId = roomId;
        Sync();
    }

    private void ShowConnection()
    {
        var state = Session.Connection;
        ConnectionLabel.Text = Strings.Get(state == ConnectionState.Offline ? "ConnectionOffline" : "ConnectionConnecting");
        ConnectionLabel.Visibility = state == ConnectionState.Live ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ScheduleMidnight()
    {
        _midnight.Interval = TimeLabels.UntilMidnight(DateTime.Now) + TimeSpan.FromSeconds(1);
        _midnight.Start();
    }

    /// <summary>At midnight "today" becomes "Yesterday": every contextual time is worded again.</summary>
    private void OnMidnight()
    {
        RefreshRows();
        ScheduleMidnight();
    }

    public bool FocusSearch() => SearchBox.Focus(FocusState.Keyboard);

    /// <summary>Ctrl and K go to the search of rooms, people and messages from anywhere in the window.</summary>
    private void OnSearchShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) => args.Handled = FocusSearch();

    public bool Escape()
    {
        if (SearchBox.Text.Length == 0) return false;
        SearchBox.Text = "";
        CloseSearch();
        return true;
    }
}
