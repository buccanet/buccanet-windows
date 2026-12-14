using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Media;

/// <summary>What the media of a bubble need from the conversation: opening one, and the voice messages that follow.</summary>
public sealed record MediaContext(ShellContext Shell, Action<string> Open, Func<IEnumerable<(ChatMessage, AttachmentView)>> Following);

/// <summary>
/// The attachments of a bubble: photos and videos as one picture or an album grid with "+N", voice messages with
/// their waveform, and files as cards. The person's uploads can be stopped, and a stopped or failed one resumes
/// from its first chunk not sent.
/// </summary>
public static class MediaParts
{
    private const double AlbumWidth = 320;
    private const double MaxHeight = 360;
    private const double Gap = 2;

    public static void Add(Panel panel, ChatMessage message, MediaContext context)
    {
        var visual = message.Attachments.Where(a => a.Kind is AttachmentKind.Image or AttachmentKind.Video).ToList();
        if (visual.Count > 0) panel.Children.Add(Album(visual, message, context));
        foreach (var voice in message.Attachments.Where(a => a.Kind == AttachmentKind.Voice)) panel.Children.Add(new Voice.VoiceBubble(message, voice, context.Following));
        foreach (var file in message.Attachments.Where(a => a.Kind is AttachmentKind.File or AttachmentKind.Audio)) panel.Children.Add(new FileCard(file, context.Shell));
        var stopped = message.Own ? message.Attachments.Where(a => a.State == TransferState.Failed).ToList() : [];
        if (stopped.Count > 0) panel.Children.Add(ResumeButton(message, stopped, context.Shell));
    }

    private static UIElement Album(List<AttachmentView> items, ChatMessage message, MediaContext context)
    {
        if (items.Count == 1)
        {
            var single = items[0];
            var (width, height) = MediaRules.BubbleBox(single.Width, single.Height, AlbumWidth, MaxHeight);
            return Tile(single, width, height, message, context, null);
        }
        var grid = new Grid { RowSpacing = Gap, ColumnSpacing = Gap, Width = AlbumWidth };
        var shown = items.Take(4).ToList();
        var cell = (AlbumWidth - Gap) / 2;
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var r = 0; r < (shown.Count + 1) / 2; r++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < shown.Count; i++)
        {
            var more = i == 3 && items.Count > 4 ? $"+{items.Count - 4}" : null;
            var wide = shown.Count == 3 && i == 0;
            var tile = Tile(shown[i], wide ? AlbumWidth : cell, cell, message, context, more);
            var slot = shown.Count == 3 && i > 0 ? i + 1 : i;
            Grid.SetRow(tile, slot / 2);
            Grid.SetColumn(tile, slot % 2);
            if (wide) Grid.SetColumnSpan(tile, 2);
            grid.Children.Add(tile);
        }
        return grid;
    }

    private static MediaTile Tile(AttachmentView attachment, double width, double height, ChatMessage message, MediaContext context, string? more)
    {
        var tile = new MediaTile(width, height);
        Action? cancel = message.Own ? () => context.Shell.Try(() => context.Shell.Session.Client.CancelUpload(message.RoomId, attachment.Id)) : null;
        tile.Show(attachment, context.Shell.Session, more, cancel);
        tile.Click += (_, _) => context.Open(attachment.Id);
        return tile;
    }

    private static HyperlinkButton ResumeButton(ChatMessage message, List<AttachmentView> stopped, ShellContext shell)
    {
        var button = new HyperlinkButton { Content = Strings.Get("RetryTransfer") };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, "transfer-retry");
        button.Click += (_, _) => shell.Try(async () =>
        {
            foreach (var attachment in stopped) await shell.Session.Client.ResumeUpload(message.RoomId, attachment.Id);
        });
        return button;
    }
}
