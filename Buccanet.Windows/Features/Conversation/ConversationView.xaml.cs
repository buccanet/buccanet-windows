using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Lock;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Features.Rooms;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// The open room: its header, the timeline and the composer. Opening shows what the device holds at once, at the
/// first unread message when there is one, and every event lands on the message of its id.
/// </summary>
public sealed partial class ConversationView : UserControl, IBubbleHost
{
    private ShellContext? _context;
    private TimelineController? _timeline;
    private string? _target;

    public ConversationView() => InitializeComponent();

    public event Action? RoomClosed;

    /// <summary>A room to open from inside the conversation, as a member's chat or a starred message; the window selects it in the list and opens it.</summary>
    public event Action<string, string?>? OpenRequested;

    private void OpenElsewhere(string roomId, string? messageId = null) => OpenRequested?.Invoke(roomId, messageId);

    /// <summary>The back button of a narrow window was pressed.</summary>
    public event Action? BackRequested;

    /// <summary>In a narrow window, the header offers a way back to the list.</summary>
    public void ShowBack(bool shown) => BackButton.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;

    private void OnBack(object sender, RoutedEventArgs e) => BackRequested?.Invoke();

    /// <summary>A room came into view or left it.</summary>
    public event Action? RoomShown;

    public ShellContext Context => _context!;

    public RoomInfo? Room => _timeline?.Room;

    private Session Session => _context!.Session;

    /// <summary>The window has the focus, so messages the person sees count as read.</summary>
    public bool WindowActive { get; set; } = true;

    public void Attach(ShellContext context)
    {
        if (_context is not null) return;
        _context = context;
        _timeline = new TimelineController(context.Session, action => DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => action()));
        _timeline.Changed += OnTimelineChanged;
        Timeline.ItemsSource = _timeline.Rows;
        Timeline.ItemTemplate = new TimelineFactory(this);
        Composer.Attach(context, this);
        Composer.EditLatestRequested += EditLatest;
        context.Session.Received += OnReceived;
        context.Session.Rooms.Changed += OnRoomsChanged;
        AttachScrolling();
        Scroller.SizeChanged += (_, e) =>
        {
            if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 1) RefreshRows();
            // A notice or a banner taking room keeps the newest message in view while the person follows it.
            if (e.NewSize.Height < e.PreviousSize.Height && _atBottom) AfterLayout(() =>
            {
                if (_atBottom) ToBottom("view shrank");
            });
        };
        ActualThemeChanged += (_, _) =>
        {
            if (Room is { } room) Wallpapers.Wallpapers.Apply(Wallpaper, room.RoomId);
            RefreshRows();
        };
    }

    /// <summary>Whether a room is open and in front of the person, so its messages need no notification.</summary>
    public bool Showing(string roomId) => WindowActive && Room?.RoomId == roomId;

    /// <summary>Opens a room, after Windows Hello when it is locked, at a message when one is named.</summary>
    public async void Open(string roomId, string? messageId = null)
    {
        if (_timeline is null || Session.Rooms.Find(roomId) is not { } room) return;
        if (room.Locked && _timeline.Room?.RoomId != roomId && !await ChatLock.VerifyAsync(Context, "LockReasonOpen"))
        {
            RoomClosed?.Invoke();
            return;
        }
        if (_timeline.Room?.RoomId == roomId && messageId is not null)
        {
            await RevealAsync(messageId);
            return;
        }
        LeaveRoom();
        _target = messageId;
        ShowRoom(room);
        LoadingRing.IsActive = true;
        LoadingRing.Visibility = Visibility.Visible;
        try
        {
            await _timeline.OpenAsync(room, messageId);
        }
        catch (Exception error)
        {
            Context.ShowNotice(Strings.Failure(error));
        }
        finally
        {
            LoadingRing.IsActive = false;
            LoadingRing.Visibility = Visibility.Collapsed;
        }
    }

    private void LeaveRoom()
    {
        _expanded.Clear();
        ForgetPendingPlace();
        ReadBeforeLeaving();
        // Until the next room settles where it opens, messages arriving while it loads do not take the view down.
        _atBottom = false;
        if (_timeline?.Room is { } previous) Composer.Leave(previous.RoomId);
        EndSelection();
        CloseRoomSearch();
        _newCount = 0;
        ShowJump(false);
    }

    private void ShowRoom(RoomInfo room)
    {
        EmptyState.Visibility = Visibility.Collapsed;
        Header.Visibility = Visibility.Visible;
        Scroller.Visibility = Visibility.Visible;
        Composer.Visibility = Visibility.Visible;
        ShowHeader(room);
        Composer.Open(room);
        ShowPinned(room);
        Wallpapers.Wallpapers.Apply(Wallpaper, room.RoomId);
        RoomShown?.Invoke();
    }

    private void ShowHeader(RoomInfo room)
    {
        var title = RoomNames.Of(room);
        RoomTitle.Text = title;
        HeaderAvatar.DisplayName = title;
        DisappearingIcon.Visibility = room.DisappearingSecs > 0 ? Visibility.Visible : Visibility.Collapsed;
        ToolTipService.SetToolTip(DisappearingIcon, Strings.Format("DisappearingTooltip", SystemTexts.Disappearing(room.DisappearingSecs)));
        InviteButton.Visibility = room.Admin && RoomListPreview.IsGroup(room) ? Visibility.Visible : Visibility.Collapsed;
        var details = Strings.Get(RoomListPreview.IsGroup(room) ? "RoomDetails" : "ContactInfo");
        ToolTipService.SetToolTip(TitleButton, details);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(TitleButton, details);
        var search = Strings.Get(RoomListPreview.IsGroup(room) ? "RoomSearchPlaceholder" : "ChatSearchPlaceholder");
        RoomSearchBox.PlaceholderText = search;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(RoomSearchBox, search);
        ShowSubtitle(room);
        ShowStranger(room);
        ShowMentions(room);
        _ = LoadHeaderPhotoAsync(room);
    }

    private async Task LoadHeaderPhotoAsync(RoomInfo room)
    {
        var picture = await Pictures.Room(Session, room);
        if (Room?.RoomId == room.RoomId) HeaderAvatar.ProfilePicture = picture;
    }

    private void OnRoomsChanged()
    {
        if (_timeline?.Room is not { } open) return;
        if (Session.Rooms.Find(open.RoomId) is not { } room)
        {
            Close();
            return;
        }
        _timeline.RoomChanged(room);
        ShowHeader(room);
        ShowPinned(room);
        Composer.RoomChanged(room);
    }

    private void OnReceived(ClientEvent clientEvent)
    {
        _timeline?.Apply(clientEvent);
        if (clientEvent is ClientEvent.Activity activity && activity.RoomId == Room?.RoomId) ShowSubtitle(Room);
        if (clientEvent is ClientEvent.ChangeRefused refused && refused.RoomId == Room?.RoomId) Refused(refused);
    }

    /// <summary>Up in an empty composer edits the person's latest message, while its edit window is open.</summary>
    private bool EditLatest()
    {
        var latest = _timeline?.Messages.LastOrDefault(m => m.Own && m.Seq > 0 && !m.Deleted && m.Attachments.Length == 0 && m.Poll is null && m.Event is null);
        if (latest is null || DateTimeOffset.TryParse(latest.At, out var at) && DateTimeOffset.Now - at > TimeSpan.FromMinutes(15)) return false;
        Composer.StartEdit(latest);
        return true;
    }

    /// <summary>Closes the room, as when the person left it or it was removed.</summary>
    public void Close()
    {
        LeaveRoom();
        _timeline?.Close();
        Header.Visibility = Visibility.Collapsed;
        PinnedBar.Visibility = Visibility.Collapsed;
        Scroller.Visibility = Visibility.Collapsed;
        Composer.Visibility = Visibility.Collapsed;
        EmptyState.Visibility = Visibility.Visible;
        KeepPlaceSoon();
        RoomClosed?.Invoke();
        RoomShown?.Invoke();
    }

    /// <summary>Escape closes the innermost thing open: the selection, a reply or edit, then the room's search.</summary>
    public bool Escape()
    {
        if (_selecting)
        {
            EndSelection();
            return true;
        }
        if (Composer.Escape()) return true;
        if (RoomSearchBar.Visibility == Visibility.Visible)
        {
            CloseRoomSearch();
            return true;
        }
        return false;
    }
}
