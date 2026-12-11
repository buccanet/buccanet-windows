using Buccanet.Windows.Core;
using Buccanet.Windows.Features.Notifications;
using Buccanet.Windows.Features.Voice;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using WinRT.Interop;

namespace Buccanet.Windows.Features.Shell;

/// <summary>The window: onboarding until the device exists, then the rooms beside the open conversation.</summary>
public sealed partial class MainWindow : Window
{
    private readonly Session _session;
    private readonly ShellContext _context;

    public MainWindow()
    {
        InitializeComponent();
        Title = Strings.Get("AppTitle");
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32(1180, 760));
        _session = new Session(SecureStore.Default(), action => DispatcherQueue.TryEnqueue(() => action()));
        _context = new ShellContext(_session, WindowNative.GetWindowHandle(this), ShowNotice);
        _session.Notice += notice => ShowNotice(Strings.Of(notice));
        Onboarding.Created += ShowChat;
        RoomList.RoomChosen += (roomId, messageId) => Conversation.Open(roomId, messageId);
        Conversation.RoomClosed += () => RoomList.ClearSelection();
        Activated += OnActivated;
        _ = OpenAsync();
    }

    private async Task OpenAsync()
    {
        if (!_session.HasDevice)
        {
            Onboarding.Attach(_context);
            Onboarding.Visibility = Visibility.Visible;
            return;
        }
        try
        {
            await _session.OpenAsync();
            ShowChat();
        }
        catch (Exception error)
        {
            ShowNotice(Strings.Failure(error));
        }
    }

    private void ShowChat()
    {
        Onboarding.Visibility = Visibility.Collapsed;
        ChatView.Visibility = Visibility.Visible;
        RoomList.Attach(_context);
        Conversation.Attach(_context);
        Wallpapers.Wallpapers.Load(_session.LocalDirectory);
        VoicePlayer.Shared.Attach(_session, DispatcherQueue);
        MiniPlayer.Follow(() => Conversation.Room?.RoomId);
        Conversation.RoomShown += MiniPlayer.Show;
        Toasts.Attach(_context, DispatcherQueue, Conversation.Showing, OpenFromNotification);
    }

    /// <summary>A notification was clicked: the window comes forward on its room.</summary>
    private void OpenFromNotification(string roomId)
    {
        Activate();
        RoomList.Select(roomId);
        Conversation.Open(roomId);
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        var active = args.WindowActivationState != WindowActivationState.Deactivated;
        Conversation.WindowActive = active;
        if (ChatView.Visibility == Visibility.Visible) _session.Client.SetAway(!active);
    }

    private void OnSearchRooms(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = RoomList.FocusSearch();
    }

    private void OnSearchRoom(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = Conversation.OpenRoomSearch();
    }

    /// <summary>Escape closes the innermost thing open: a banner or search in the room, then the room search field.</summary>
    private void OnEscape(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = Conversation.Escape() || RoomList.Escape();
    }

    private void ShowNotice(string text)
    {
        NoticeBar.Message = text;
        NoticeBar.IsOpen = true;
    }
}
