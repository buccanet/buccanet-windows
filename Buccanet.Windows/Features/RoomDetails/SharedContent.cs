using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Media;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Buccanet.Windows.Features.RoomDetails;

/// <summary>
/// What a room's members shared across its whole history, newest first, by kind: photos and videos, files, voice
/// messages, links and polls, as <c>shared_in_room</c> gathers them.
/// </summary>
public sealed class SharedContent(ShellContext context, string roomId, Action<string, string> openMessage)
{
    public static readonly SharedKind[] Kinds = [SharedKind.Media, SharedKind.Files, SharedKind.Voice, SharedKind.Links, SharedKind.Polls];
    private readonly StackPanel _items = new() { Spacing = 6 };
    private readonly StackPanel _chips = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    private SharedKind _kind = SharedKind.Media;

    public UIElement View()
    {
        ShowChips();
        _ = LoadAsync();
        return new StackPanel { Spacing = 8, Children = { new ScrollViewer { Content = _chips, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollMode = ScrollMode.Disabled }, _items } };
    }

    public static string Label(SharedKind kind) => Strings.Get("Shared" + kind);

    private void ShowChips()
    {
        _chips.Children.Clear();
        foreach (var kind in Kinds)
        {
            var chip = Chips.Choice(Label(kind), kind == _kind, async () =>
            {
                _kind = kind;
                ShowChips();
                await LoadAsync();
            });
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(chip, "shared-" + kind);
            _chips.Children.Add(chip);
        }
    }

    private async Task LoadAsync()
    {
        _items.Children.Clear();
        var messages = await context.Session.Client.SharedInRoom(roomId, _kind);
        if (messages.Length == 0) _items.Children.Add(new TextBlock { Text = Strings.Get("SharedNone"), Style = (Style)Application.Current.Resources["SecondaryTextStyle"] });
        if (_kind == SharedKind.Media) ShowMedia(messages);
        else foreach (var message in messages.Take(60)) _items.Children.Add(Row(message));
    }

    private void ShowMedia(ChatMessage[] messages)
    {
        var viewed = messages.SelectMany(m => m.Attachments.Where(a => a.Kind is AttachmentKind.Image or AttachmentKind.Video).Select(a => new ViewedMedia(m, a))).ToList();
        var grid = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 84, ItemHeight = 84 };
        for (var i = 0; i < Math.Min(60, viewed.Count); i++)
        {
            var index = i;
            var tile = new MediaTile(80, 80);
            tile.Show(viewed[i].Attachment, context.Session, null);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(tile, "shared-media");
            tile.Click += (_, _) => MediaViewer.Open(context, _items.XamlRoot, viewed, index);
            grid.Children.Add(tile);
        }
        _items.Children.Add(grid);
    }

    /// <summary>A file, voice message, link or poll with who sent it and when; choosing it opens it in the room.</summary>
    private Button Row(ChatMessage message)
    {
        var what = _kind switch
        {
            SharedKind.Links => LinkPreviews.FirstLink(message.Text) ?? message.Text,
            SharedKind.Polls => message.Poll?.Question ?? message.Text,
            _ => message.Attachments.FirstOrDefault()?.Name ?? Strings.Get(_kind == SharedKind.Voice ? "KindVoice" : "KindFile"),
        };
        var when = TimeLabels.Local(message.At) is { } at ? at.ToString("g", Strings.Culture) : "";
        var body = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = RoomListPreview.OneLine(what), TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = $"{(message.Own ? Strings.Get("You") : message.AuthorName)} · {when}", Style = (Style)Application.Current.Resources["MetaTextStyle"] },
            },
        };
        var row = new Button { Content = body, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(row, "shared-item");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(row, $"{RoomListPreview.OneLine(what)}, {(message.Own ? Strings.Get("You") : message.AuthorName)}, {when}");
        row.Click += (_, _) => openMessage(message.RoomId, message.Id);
        return row;
    }
}
