using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Actions;

/// <summary>How far each member got with a message of the person: read, delivered, or waiting; it follows new ticks.</summary>
public sealed class MessageInfoDialog
{
    private readonly ShellContext _context;
    private readonly ChatMessage _message;
    private readonly StackPanel _lines = new() { Spacing = 4, Width = 360 };

    private MessageInfoDialog(ShellContext context, ChatMessage message)
    {
        _context = context;
        _message = message;
    }

    public static async Task ShowAsync(ShellContext context, XamlRoot root, ChatMessage message)
    {
        var dialog = new MessageInfoDialog(context, message);
        await dialog.LoadAsync();
        context.Session.Received += dialog.OnReceived;
        await Dialogs.Show(root, Strings.Get("MessageInfoTitle"), new ScrollViewer { Content = dialog._lines, MaxHeight = 420 });
        context.Session.Received -= dialog.OnReceived;
    }

    private async void OnReceived(ClientEvent clientEvent)
    {
        if (clientEvent is ClientEvent.Delivery delivery && delivery.RoomId == _message.RoomId) await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var receipts = await _context.Session.Client.Receipts(_message.RoomId, _message.Id);
        _lines.Children.Clear();
        Section("InfoRead", receipts.Where(r => r.Read));
        Section("InfoDelivered", receipts.Where(r => r.Received && !r.Read));
        Section("InfoWaiting", receipts.Where(r => !r.Received));
    }

    private void Section(string key, IEnumerable<Receipt> receipts)
    {
        var list = receipts.ToList();
        if (list.Count == 0) return;
        _lines.Children.Add(new TextBlock { Text = Strings.Get(key), Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], Margin = new Thickness(0, 8, 0, 0) });
        foreach (var receipt in list) _lines.Children.Add(new TextBlock { Text = receipt.Name, Margin = new Thickness(8, 2, 0, 2) });
    }
}
