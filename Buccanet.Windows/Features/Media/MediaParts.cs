using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Media;

/// <summary>
/// The attachments of a bubble: photos and videos as one picture or an album grid with "+N", voice messages with
/// their waveform, and files as cards.
/// </summary>
public static class MediaParts
{
    private const double AlbumWidth = 320;
    private const double MaxHeight = 360;
    private const double Gap = 2;

    public static void Add(Panel panel, ChatMessage message, ShellContext context, Action<string> open, Action retry, Func<IEnumerable<(ChatMessage, AttachmentView)>> following)
    {
        var session = context.Session;
        var visual = message.Attachments.Where(a => a.Kind is AttachmentKind.Image or AttachmentKind.Video).ToList();
        if (visual.Count > 0) panel.Children.Add(Album(visual, session, open));
        foreach (var voice in message.Attachments.Where(a => a.Kind == AttachmentKind.Voice)) panel.Children.Add(new Voice.VoiceBubble(message, voice, following));
        foreach (var file in message.Attachments.Where(a => a.Kind is AttachmentKind.File or AttachmentKind.Audio)) panel.Children.Add(new FileCard(file, context));
        if (message.Own && message.Attachments.Any(a => a.State == TransferState.Failed)) panel.Children.Add(RetryButton(retry));
    }

    private static UIElement Album(List<AttachmentView> items, Session session, Action<string> open)
    {
        if (items.Count == 1)
        {
            var single = items[0];
            var (width, height) = MediaRules.BubbleBox(single.Width, single.Height, AlbumWidth, MaxHeight);
            return Tile(single, width, height, session, open, null);
        }
        var grid = new Grid { RowSpacing = Gap, ColumnSpacing = Gap, Width = AlbumWidth };
        var shown = items.Take(4).ToList();
        var columns = 2;
        var rows = (shown.Count + 1) / 2;
        var cell = (AlbumWidth - Gap) / columns;
        for (var c = 0; c < columns; c++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var r = 0; r < rows; r++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < shown.Count; i++)
        {
            var more = i == 3 && items.Count > 4 ? $"+{items.Count - 4}" : null;
            var wide = shown.Count == 3 && i == 0;
            var tile = Tile(shown[i], wide ? AlbumWidth : cell, cell, session, open, more);
            var slot = shown.Count == 3 ? (i == 0 ? 0 : i + 1) : i;
            Grid.SetRow(tile, slot / columns);
            Grid.SetColumn(tile, slot % columns);
            if (wide) Grid.SetColumnSpan(tile, 2);
            grid.Children.Add(tile);
        }
        return grid;
    }

    private static MediaTile Tile(AttachmentView attachment, double width, double height, Session session, Action<string> open, string? more)
    {
        var tile = new MediaTile(width, height);
        tile.Show(attachment, session, more);
        tile.Click += (_, _) => open(attachment.Id);
        return tile;
    }

    private static HyperlinkButton RetryButton(Action retry)
    {
        var button = new HyperlinkButton { Content = Localization.Strings.Get("RetryTransfer") };
        button.Click += (_, _) => retry();
        return button;
    }
}
