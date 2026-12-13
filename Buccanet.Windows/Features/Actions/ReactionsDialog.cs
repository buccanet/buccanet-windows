using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Buccanet.Windows.Features.Actions;

/// <summary>
/// Who reacted and with what, with a filter per emoji; it follows new reactions while open, and the person's own line
/// takes the reaction back.
/// </summary>
public sealed class ReactionsDialog
{
    private readonly ShellContext _context;
    private readonly ChatMessage _message;
    private readonly StackPanel _filters = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    private readonly StackPanel _people = new() { Spacing = 4 };
    private ReactionDetail[] _details = [];
    private string? _filter;

    private ReactionsDialog(ShellContext context, ChatMessage message)
    {
        _context = context;
        _message = message;
    }

    public static async Task ShowAsync(ShellContext context, XamlRoot root, ChatMessage message)
    {
        var dialog = new ReactionsDialog(context, message);
        await dialog.LoadAsync();
        context.Session.Received += dialog.OnReceived;
        var body = new StackPanel { Spacing = 12, Width = 360, Children = { dialog._filters, new ScrollViewer { Content = dialog._people, MaxHeight = 360 } } };
        await Dialogs.Show(root, Strings.Get("ReactionsTitle"), body);
        context.Session.Received -= dialog.OnReceived;
    }

    private async void OnReceived(ClientEvent clientEvent)
    {
        if (clientEvent is ClientEvent.MessageUpdated { UpdatedMessage.Id: var id } && id == _message.Id) await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _details = await _context.Session.Client.Reactions(_message.RoomId, _message.Id);
        if (_filter is not null && _details.All(d => d.Emoji != _filter)) _filter = null;
        Render();
    }

    private void Render()
    {
        _filters.Children.Clear();
        AddFilter(null, Strings.Format("ReactionsAll", _details.Length));
        foreach (var group in _details.GroupBy(d => d.Emoji)) AddFilter(group.Key, $"{group.Key} {group.Count()}");
        _people.Children.Clear();
        foreach (var detail in _details.Where(d => _filter is null || d.Emoji == _filter)) _people.Children.Add(Line(detail));
    }

    private void AddFilter(string? emoji, string label)
    {
        _filters.Children.Add(Design.Chips.Choice(label, _filter == emoji, () =>
        {
            _filter = emoji;
            Render();
        }));
    }

    private UIElement Line(ReactionDetail detail)
    {
        var text = $"{detail.Emoji}  {(detail.Own ? Strings.Get("You") : detail.Name)}";
        if (!detail.Own) return new TextBlock { Text = text, Margin = new Thickness(8, 6, 8, 6) };
        var mine = new Button { Content = new StackPanel { Children = { new TextBlock { Text = text }, new TextBlock { Text = Strings.Get("ReactionTapToRemove"), Style = (Style)Application.Current.Resources["MetaTextStyle"] } } } };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(mine, "reaction-mine");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(mine, $"{text}, {Strings.Get("ReactionTapToRemove")}");
        mine.Click += (_, _) => _context.Try(() => _context.Session.Client.React(_message.RoomId, _message.Id, ""));
        return mine;
    }
}
