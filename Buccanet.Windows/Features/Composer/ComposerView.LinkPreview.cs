using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Settings;
using Buccanet.Windows.Rules;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Buccanet.Windows.Features.Composer;

/// <summary>
/// The preview of the first link the person writes, when they allow link previews: fetched by this device a moment
/// after typing stops, shown above the field, removable, and sent with the text.
/// </summary>
public sealed partial class ComposerView
{
    private static readonly TimeSpan PreviewPace = TimeSpan.FromMilliseconds(700);
    private DispatcherQueueTimer? _previewTimer;
    private CancellationTokenSource? _previewFetch;
    private LinkPreview? _preview;
    private string? _dismissedUrl;

    private void UpdateLinkPreview()
    {
        var url = AppSettings.Current.LinkPreviews && Draft.Editing is null ? LinkPreviews.FirstLink(Input.Text) : null;
        if (url is null || url == _dismissedUrl)
        {
            HidePreview();
            return;
        }
        if (url == _preview?.Url) return;
        _previewTimer ??= CreatePreviewTimer();
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    private DispatcherQueueTimer CreatePreviewTimer()
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = PreviewPace;
        timer.IsRepeating = false;
        timer.Tick += async (_, _) => await FetchPreviewAsync();
        return timer;
    }

    private async Task FetchPreviewAsync()
    {
        if (LinkPreviews.FirstLink(Input.Text) is not { } url) return;
        _previewFetch?.Cancel();
        _previewFetch = new CancellationTokenSource();
        var preview = await LinkPreviewFetcher.FetchAsync(url, _previewFetch.Token);
        if (preview is null || LinkPreviews.FirstLink(Input.Text) != url) return;
        _preview = preview;
        LinkTitle.Text = preview.Title ?? new Uri(preview.Url).Host;
        LinkDescription.Text = preview.Description ?? "";
        LinkThumbnail.Source = await Pictures.FromBytes(preview.Thumbnail);
        LinkThumbnail.Visibility = preview.Thumbnail.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        LinkCard.Visibility = Visibility.Visible;
    }

    /// <summary>The preview to send with a text: the one shown, when it is still for the text's first link.</summary>
    private LinkPreview? PreviewFor(string text) =>
        _preview is { } preview && LinkPreviews.FirstLink(text) == preview.Url && LinkCard.Visibility == Visibility.Visible ? preview : null;

    private void OnDismissPreview(object sender, RoutedEventArgs e)
    {
        _dismissedUrl = _preview?.Url;
        HidePreview();
    }

    private void HidePreview()
    {
        _previewTimer?.Stop();
        _previewFetch?.Cancel();
        _preview = null;
        LinkCard.Visibility = Visibility.Collapsed;
    }
}
