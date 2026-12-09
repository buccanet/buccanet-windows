using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows;

public sealed partial class MainWindow : Window
{
    private readonly Session _session;
    private string? _selected;

    public MainWindow()
    {
        InitializeComponent();
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32(1180, 760));
        _session = new Session(SecureStore.Default(), action => DispatcherQueue.TryEnqueue(() => action()));
        _session.Changed += Render;
        _session.Notice += ShowNotice;
        _ = OpenAsync();
    }

    private async Task OpenAsync()
    {
        if (!_session.HasDevice)
        {
            Onboarding.Visibility = Visibility.Visible;
            return;
        }
        await _session.OpenAsync();
        ShowChat();
    }

    private async void OnStart(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text)) return;
        StartButton.IsEnabled = false;
        StartButton.Content = "Creating your keys…";
        try
        {
            await _session.CreateDeviceAsync(NameBox.Text.Trim());
            ShowChat();
        }
        catch (Exception error)
        {
            ShowNotice(Failures.Text(error));
            StartButton.IsEnabled = true;
            StartButton.Content = "Start chatting";
        }
    }

    private void ShowChat()
    {
        Onboarding.Visibility = Visibility.Collapsed;
        ChatView.Visibility = Visibility.Visible;
        MeLabel.Text = _session.Name;
        Render();
    }

    private void Render()
    {
        RoomsList.ItemsSource = _session.Rooms.Select(room => new RoomRow(room.RoomId, room.Title ?? "Untitled room")).ToList();
        var room = _session.Rooms.FirstOrDefault(candidate => candidate.RoomId == _selected);
        RoomTitle.Text = room?.Title ?? (room is null ? "Pick a room" : "Untitled room");
        RoomMembers.Text = room is null ? "" : string.Join(", ", room.Members.Select(member => member.Name));
        MessagesPanel.Children.Clear();
        if (_selected is null || !_session.Messages.TryGetValue(_selected, out var messages)) return;
        foreach (var message in messages) MessagesPanel.Children.Add(Bubble(message));
        MessagesScroll.UpdateLayout();
        MessagesScroll.ChangeView(null, MessagesScroll.ScrollableHeight, null);
    }

    private UIElement Bubble(ChatMessage message)
    {
        var author = new TextBlock { Text = message.Own ? "You" : message.AuthorName, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        if (message.AuthorKind == DeviceKind.Agent)
        {
            author.FontFamily = new FontFamily("Cascadia Mono");
            author.Foreground = (Brush)Application.Current.Resources["AgentBrush"];
        }
        var panel = new StackPanel { Spacing = 2, Opacity = message.Shared ? 0.7 : 1 };
        panel.Children.Add(author);
        panel.Children.Add(new TextBlock { Text = message.Text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true });
        return new Border
        {
            Child = panel,
            Padding = new Thickness(12, 8, 12, 8),
            CornerRadius = new CornerRadius(14),
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            HorizontalAlignment = message.Own ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            MaxWidth = 560,
        };
    }

    private async void OnRoomSelected(object sender, SelectionChangedEventArgs e)
    {
        if (RoomsList.SelectedItem is not RoomRow row) return;
        _selected = row.RoomId;
        await _session.RefreshMessagesAsync(row.RoomId);
    }

    private async void OnSend(object sender, RoutedEventArgs e) => await SendAsync();

    private async void OnComposerKey(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == global::Windows.System.VirtualKey.Enter) await SendAsync();
    }

    private async Task SendAsync()
    {
        var text = Composer.Text.Trim();
        if (_selected is null || text.Length == 0) return;
        Composer.Text = "";
        try { await _session.SendAsync(_selected, text); }
        catch (Exception error) { Composer.Text = text; ShowNotice(Failures.Text(error)); }
    }

    private async void OnNewRoom(object sender, RoutedEventArgs e)
    {
        var title = new TextBox { Header = "Name" };
        var approval = new ToggleSwitch { Header = "Approve each join", IsOn = true };
        var body = new StackPanel { Spacing = 12, Children = { title, approval } };
        if (await Ask("New room", body, "Create") != ContentDialogResult.Primary) return;
        var room = await _session.CreateRoomAsync(title.Text, approval.IsOn);
        _selected = room.RoomId;
        Render();
    }

    private async void OnJoin(object sender, RoutedEventArgs e)
    {
        var link = new TextBox { Header = "Invite link" };
        if (await Ask("Join a room", link, "Ask to join") != ContentDialogResult.Primary) return;
        try { await _session.JoinAsync(link.Text.Trim()); }
        catch (Exception error) { ShowNotice(Failures.Text(error)); }
    }

    private async void OnInvite(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var link = await _session.InviteAsync(_selected);
        var text = new TextBox { Text = link, IsReadOnly = true, Header = "Send this link to a person, or paste it to an agent with “join this chat”." };
        if (await Ask("Invite to this room", text, "Copy link") != ContentDialogResult.Primary) return;
        var package = new global::Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(link);
        global::Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
    }

    private async void OnPeople(object sender, RoutedEventArgs e)
    {
        var room = _session.Rooms.FirstOrDefault(candidate => candidate.RoomId == _selected);
        if (room is null) return;
        var list = new StackPanel { Spacing = 8 };
        foreach (var request in _session.Pending.Where(pending => pending.RoomId == room.RoomId).ToList())
        {
            var letIn = new Button { Content = $"Let {request.Name} in", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
            letIn.Click += async (_, _) =>
            {
                letIn.IsEnabled = false;
                try { await _session.DecideAsync(request, true); }
                catch (Exception error) { letIn.IsEnabled = true; ShowNotice(Failures.Text(error)); }
            };
            list.Children.Add(letIn);
        }
        foreach (var member in room.Members)
        {
            var kind = member.Kind == DeviceKind.Agent ? "agent" : "person";
            list.Children.Add(new TextBlock { Text = $"{member.Name} · {kind}{(member.Admin ? ", admin" : "")}" });
        }
        await Ask("People", list, null);
    }

    private async Task<ContentDialogResult> Ask(string title, UIElement body, string? primary)
    {
        var dialog = new ContentDialog { Title = title, Content = body, CloseButtonText = "Close", XamlRoot = Content.XamlRoot };
        if (primary is not null) dialog.PrimaryButtonText = primary;
        return await dialog.ShowAsync();
    }

    private void ShowNotice(string text)
    {
        NoticeBar.Message = text;
        NoticeBar.IsOpen = true;
    }

    private sealed record RoomRow(string RoomId, string Title);
}
