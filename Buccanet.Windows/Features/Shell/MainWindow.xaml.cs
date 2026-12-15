using System.Globalization;
using Buccanet.Windows.Core;
using Buccanet.Windows.Features.Notifications;
using Buccanet.Windows.Features.Settings;
using Buccanet.Windows.Features.Voice;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using WinRT.Interop;

namespace Buccanet.Windows.Features.Shell;

/// <summary>The window: onboarding until the device exists, then the navigation with the rooms beside the open conversation.</summary>
public sealed partial class MainWindow : Window
{
    private readonly Session _session;
    private readonly ShellContext _context;

    public MainWindow()
    {
        InitializeComponent();
        Title = Strings.Get("AppTitle");
        Root.FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32(1180, 760));
        _session = new Session(SecureStore.Default(), action => DispatcherQueue.TryEnqueue(() => action()));
        _context = new ShellContext(_session, WindowNative.GetWindowHandle(this), ShowNotice);
        _session.Notice += notice => ShowNotice(Strings.Of(notice));
        _session.Unsent += ShowUnsent;
        Onboarding.Created += ShowChat;
        RoomList.RoomChosen += (roomId, messageId) => Conversation.Open(roomId, messageId);
        RoomList.ArchiveShown += archive => Navigation.SelectedItem = archive ? ArchivedItem : ChatsItem;
        Navigation.Loaded += (_, _) => _destination = ChatsItem;
        Conversation.RoomClosed += () => RoomList.ClearSelection();
        Conversation.RoomShown += Arrange;
        Conversation.OpenRequested += OpenEverywhere;
        Conversation.BackRequested += () => Conversation.Close();
        Activated += OnActivated;
        AddShortcutsAccelerator();
        Closed += (_, _) => KeepPlace();
        _ = OpenAsync();
    }

    private async Task OpenAsync()
    {
        ErrorLog.Open(_session.LocalDirectory);
        TraceLog.Open(_session.LocalDirectory);
        TraceLog.Write($"motion: animations {(Design.SystemPreferences.ReducedMotion ? "reduced" : "on")}");
        FrameWatch.Start();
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
        Navigation.Visibility = Visibility.Visible;
        AppSettings.Load(_session.LocalDirectory);
        Root.RequestedTheme = AppSettings.Current.Theme;
        Wallpapers.Wallpapers.Load(_session.LocalDirectory);
        RoomList.Attach(_context);
        Conversation.Attach(_context);
        VoicePlayer.Shared.Attach(_session, DispatcherQueue);
        VoicePlayer.Shared.Failed += () => ShowNotice(Strings.Get("VoiceCannotPlay"));
        MiniPlayer.Follow(() => Conversation.Room?.RoomId);
        Conversation.RoomShown += MiniPlayer.Show;
        Conversation.PlaceSettled += place => SavePlace(place, "the view settled");
        Toasts.Attach(_context, DispatcherQueue, Conversation.Showing, OpenFromNotification);
        Arrange();
        ResumePlace();
    }

    /// <summary>Opens the room the person left the app in, where they were reading.</summary>
    private void ResumePlace()
    {
        var place = LastPlace.Load(_session.LocalDirectory);
        TraceLog.Write($"launch read place room={place?.RoomId ?? "none"} message={place?.MessageId ?? "none"} known={place is not null && _session.Rooms.Find(place.RoomId) is not null}");
        if (place is null || _session.Rooms.Find(place.RoomId) is null) return;
        RoomList.Select(place.RoomId);
        Conversation.Resume(place);
    }

    private void KeepPlace()
    {
        if (Navigation.Visibility == Visibility.Visible) SavePlace(Conversation.Place(), "the window closed");
    }

    private void SavePlace(LastPlace? place, string when)
    {
        TraceLog.Write($"place saved as {when}: room={place?.RoomId ?? "none"} message={place?.MessageId ?? "none"}");
        LastPlace.Save(_session.LocalDirectory, place);
    }

    /// <summary>A notification was clicked: the window comes forward on its room.</summary>
    private void OpenFromNotification(string roomId)
    {
        Activate();
        OpenEverywhere(roomId, null);
    }

    /// <summary>A room opened from elsewhere than the list, as a member's sheet, is also the one the list selects.</summary>
    private void OpenEverywhere(string roomId, string? messageId)
    {
        RoomList.Select(roomId);
        Conversation.Open(roomId, messageId);
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        var active = args.WindowActivationState != WindowActivationState.Deactivated;
        Conversation.WindowActive = active;
        if (Navigation.Visibility == Visibility.Visible) _session.Client.SetAway(!active);
    }

    /// <summary>Escape closes the innermost thing open: a banner or search in the room, then the room search field.</summary>
    private void OnEscape(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) => args.Handled = Conversation.Escape() || RoomList.Escape();

    private async void OnNewGroup(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await RoomList.NewGroupAsync();
    }

    private void OnNextRoom(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) => Step(args, 1);

    private void OnPreviousRoom(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) => Step(args, -1);

    /// <summary>
    /// Alt and an arrow move between rooms only from an empty field, and never while an input method composes: in a
    /// field with text, the arrows stay with the text.
    /// </summary>
    private void Step(KeyboardAcceleratorInvokedEventArgs args, int direction)
    {
        if (Conversation.Composing || FocusedText() is { Length: > 0 }) return;
        args.Handled = true;
        RoomList.Step(direction);
    }

    private string? FocusedText() => FocusManager.GetFocusedElement(Root.XamlRoot) switch
    {
        TextBox box => box.Text,
        AutoSuggestBox box => box.Text,
        _ => null,
    };

    /// <summary>Ctrl and / open the sheet of shortcuts; its key has no name, so it is set here.</summary>
    private void AddShortcutsAccelerator()
    {
        var shortcuts = new KeyboardAccelerator { Key = (global::Windows.System.VirtualKey)191, Modifiers = global::Windows.System.VirtualKeyModifiers.Control };
        shortcuts.Invoked += async (_, args) =>
        {
            if (Conversation.Composing) return;
            args.Handled = true;
            await ShortcutsDialog.ShowAsync(Root.XamlRoot);
        };
        Root.KeyboardAccelerators.Add(shortcuts);
    }

    /// <summary>
    /// A room the person is no longer in took texts never sent there: the bar says how many and offers to copy them, so
    /// none is lost without the person knowing.
    /// </summary>
    private void ShowUnsent(UnsentTexts unsent)
    {
        var room = unsent.Title ?? Strings.Get("UnsentRoomUnnamed");
        UnsentBar.Message = Strings.Plural("Unsent", unsent.Texts.Length, room, unsent.Texts.Length);
        var copy = new Microsoft.UI.Xaml.Controls.Button { Content = Strings.Get("UnsentCopy") };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(copy, "unsent-copy");
        copy.Click += (_, _) =>
        {
            var package = new global::Windows.ApplicationModel.DataTransfer.DataPackage();
            package.SetText(string.Join(Environment.NewLine + Environment.NewLine, unsent.Texts));
            global::Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
            UnsentBar.IsOpen = false;
            ShowNotice(Strings.Get("UnsentCopied"));
        };
        UnsentBar.ActionButton = copy;
        UnsentBar.IsOpen = true;
    }

    private void ShowNotice(string text)
    {
        NoticeBar.Message = text;
        NoticeBar.IsOpen = true;
    }
}
