using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Media;

/// <summary>
/// A photo or video in a bubble. It reserves its aspect ratio before any byte arrives, shows the thumbnail, then the
/// picture; videos show their length and a play mark; a ring follows the transfer and a failed one offers Retry.
/// </summary>
public sealed partial class MediaTile : Button
{
    /// <summary>Decoded pictures in memory, up to about 64 MB of pixels; the bytes stay in the media store.</summary>
    private static readonly BoundedCache<ImageSource> Decoded = new(64L * 1024 * 1024);
    private readonly Image _image = new() { Stretch = Stretch.UniformToFill };
    private readonly ProgressRing _ring = new() { IsIndeterminate = false, Width = 40, Height = 40, Maximum = 100 };
    private readonly Grid _overlay = new();
    private string? _attachmentId;

    public MediaTile(double width, double height)
    {
        Width = width;
        Height = height;
        Padding = new Thickness(0);
        BorderThickness = new Thickness(0);
        CornerRadius = new CornerRadius(6);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(this, "media-tile");
        var root = new Grid { Background = (Brush)Application.Current.Resources["QuoteBrush"] };
        root.Children.Add(_image);
        root.Children.Add(_overlay);
        root.Children.Add(_ring);
        Content = root;
    }

    /// <param name="cancel">Stops the upload of an attachment of the person; null for others' attachments.</param>
    public void Show(AttachmentView attachment, Session session, string? moreLabel, Action? cancel = null)
    {
        var changed = _attachmentId != attachment.Id;
        _attachmentId = attachment.Id;
        ShowOverlay(attachment, moreLabel);
        if (cancel is not null && attachment.State == TransferState.Uploading) _overlay.Children.Add(CancelButton(cancel));
        var moving = attachment.State is TransferState.Uploading or TransferState.Downloading;
        _ring.Visibility = moving ? Visibility.Visible : Visibility.Collapsed;
        _ring.Value = MediaRules.Progress(attachment.Done, attachment.Total) * 100;
        var kind = Strings.Get(attachment.Kind == AttachmentKind.Video ? "KindVideo" : "KindPhoto");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, moving ? Strings.Format("TransferProgress", kind, (int)_ring.Value) : kind);
        if (changed) _image.Source = null;
        _ = LoadAsync(attachment, session);
    }

    private void ShowOverlay(AttachmentView attachment, string? moreLabel)
    {
        _overlay.Children.Clear();
        if (attachment.Kind == AttachmentKind.Video)
        {
            var play = Optics.Icon(Glyphs.Play, 28);
            play.Foreground = OnMedia();
            _overlay.Children.Add(play);
            var length = TimeLabels.Duration(TimeSpan.FromMilliseconds(attachment.DurationMs ?? 0));
            _overlay.Children.Add(Label(length, HorizontalAlignment.Left, VerticalAlignment.Bottom));
        }
        if (attachment.State == TransferState.Failed)
        {
            _overlay.Children.Add(new FontIcon { Glyph = Glyphs.Failed, FontSize = 24, Foreground = (Brush)Application.Current.Resources["FailureBrush"] });
        }
        if (moreLabel is not null)
        {
            _overlay.Background = (Brush)Application.Current.Resources["SmokeFillColorDefaultBrush"];
            _overlay.Children.Add(new TextBlock { Text = moreLabel, FontSize = 24, Foreground = OnMedia(), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        }
        else
        {
            _overlay.Background = null;
        }
    }

    private static Button CancelButton(Action cancel)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 12 },
            Style = (Style)Application.Current.Resources["IconButtonStyle"],
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, Strings.Get("UploadCancel"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, "upload-cancel");
        ToolTipService.SetToolTip(button, Strings.Get("UploadCancel"));
        button.Click += (_, _) => cancel();
        return button;
    }

    private static Brush OnMedia() => (Brush)Application.Current.Resources["TextOnAccentFillColorPrimaryBrush"];

    private static Border Label(string text, HorizontalAlignment horizontal, VerticalAlignment vertical) => new()
    {
        Child = new TextBlock { Text = text, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"], Foreground = OnMedia() },
        Background = (Brush)Application.Current.Resources["SmokeFillColorDefaultBrush"],
        Padding = new Thickness(6, 2, 6, 2),
        Margin = new Thickness(6),
        CornerRadius = new CornerRadius(4),
        HorizontalAlignment = horizontal,
        VerticalAlignment = vertical,
    };

    /// <summary>The memory a decoded picture takes, from its size scaled to the decode width, four bytes a pixel.</summary>
    private static long Cost(AttachmentView attachment, int decodeWidth)
    {
        if (decodeWidth == 0 || attachment.Width is not { } width || attachment.Height is not { } height || width == 0) return 16 * 1024;
        var scale = Math.Min(1.0, (double)decodeWidth / width);
        return (long)(width * scale * height * scale * 4);
    }

    private async Task LoadAsync(AttachmentView attachment, Session session)
    {
        var full = attachment.Kind == AttachmentKind.Image && attachment.State == TransferState.Ready;
        var key = (full ? "full:" : "thumb:") + attachment.Id;
        if (Decoded.TryGet(key, out var known))
        {
            _image.Source = known;
            return;
        }
        if (_image.Source is null && Decoded.TryGet("thumb:" + attachment.Id, out var thumb)) _image.Source = thumb;
        var bytes = full ? await session.Client.Media(attachment.Id) : await session.Client.MediaThumbnail(attachment.Id);
        var decodeWidth = full ? (int)(Width * 2) : 0;
        var picture = await Pictures.FromBytes(bytes, decodeWidth);
        if (picture is null) return;
        Decoded.Put(key, picture, Cost(attachment, decodeWidth));
        if (_attachmentId == attachment.Id) _image.Source = picture;
    }
}
