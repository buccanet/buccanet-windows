using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Features.Rooms;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Actions;

/// <summary>The starred messages, newest first, of every room or of one; choosing one jumps to it.</summary>
public static class StarredDialog
{
    public static async Task<ChatMessage?> ShowAsync(ShellContext context, XamlRoot root, string? roomId)
    {
        var starred = (await context.Session.Client.StarredMessages()).Where(m => roomId is null || m.RoomId == roomId).ToList();
        ChatMessage? chosen = null;
        var list = new StackPanel { Spacing = 2 };
        var dialog = new ContentDialog
        {
            Title = Strings.Get("StarredMessages"),
            Content = new ScrollViewer { Content = list, MaxHeight = 480 },
            CloseButtonText = Strings.Get("Close"),
            XamlRoot = root,
        };
        if (starred.Count == 0) list.Children.Add(new TextBlock { Text = Strings.Get("StarredEmpty"), Style = Shared("SecondaryTextStyle") });
        foreach (var message in starred)
        {
            var row = Row(message, context.Session);
            row.Click += (_, _) =>
            {
                chosen = message;
                dialog.Hide();
            };
            list.Children.Add(row);
        }
        await dialog.ShowAsync();
        return chosen;
    }

    private static Button Row(ChatMessage message, Session session)
    {
        var room = session.Rooms.Find(message.RoomId);
        var where = room is null ? "" : " · " + (RoomNames.Of(room));
        var when = TimeLabels.Local(message.At) is { } at ? at.ToString("g", Strings.Culture) : "";
        var text = room?.Locked == true ? Strings.Get("PreviewLocked") : RoomListPreview.OneLine(message.Text);
        var body = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = (message.Own ? Strings.Get("You") : message.AuthorName) + where, Style = Shared("BodyStrongTextBlockStyle") },
                new TextBlock { Text = text, Style = Shared("SecondaryTextStyle"), MaxLines = 2, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = when, Style = Shared("MetaTextStyle") },
            },
        };
        var row = new Button
        {
            Content = body,
            Style = Shared("IconButtonStyle"),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(8),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(row, "starred-item");
        var who = (message.Own ? Strings.Get("You") : message.AuthorName) + where;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(row, string.Join(", ", new[] { who, text, when }.Where(part => part.Length > 0)));
        return row;
    }

    private static Style Shared(string key) => (Style)Application.Current.Resources[key];
}
