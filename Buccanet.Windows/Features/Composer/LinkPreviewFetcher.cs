using Buccanet.Sdk;
using Buccanet.Windows.Features.Media;
using Buccanet.Windows.Rules;
using Windows.Storage.Streams;

namespace Buccanet.Windows.Features.Composer;

/// <summary>
/// Makes a link preview on this device, when the person allows it: reads the head of the page, then its image as a
/// thumbnail under 8 KB. Receivers show the preview without reaching the site.
/// </summary>
public static class LinkPreviewFetcher
{
    private const int PageBytes = 512 * 1024;
    private const int ImageBytes = 4 * 1024 * 1024;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };

    static LinkPreviewFetcher() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("Buccanet/1.0 (link preview)");

    public static async Task<LinkPreview?> FetchAsync(string url, CancellationToken cancel)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var page) || page.Scheme is not ("https" or "http")) return null;
        try
        {
            var html = await ReadText(page, cancel);
            var summary = LinkPreviews.Read(html, page);
            if (summary.Title is null && summary.Description is null) return null;
            var thumbnail = summary.Image is { } image ? await Thumbnail(new Uri(image), cancel) : [];
            return new LinkPreview(url, summary.Title, summary.Description, thumbnail);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or IOException or ArgumentException)
        {
            return null;
        }
    }

    private static async Task<string> ReadText(Uri page, CancellationToken cancel)
    {
        using var response = await Http.GetAsync(page, HttpCompletionOption.ResponseHeadersRead, cancel);
        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml")) return "";
        var bytes = await Limited(response, PageBytes, cancel);
        return System.Text.Encoding.UTF8.GetString(bytes);
    }

    private static async Task<byte[]> Thumbnail(Uri image, CancellationToken cancel)
    {
        using var response = await Http.GetAsync(image, HttpCompletionOption.ResponseHeadersRead, cancel);
        if (!response.IsSuccessStatusCode) return [];
        var bytes = await Limited(response, ImageBytes, cancel);
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(bytes));
        stream.Seek(0);
        var (_, _, _, thumbnail) = await MediaPreparation.EncodePicture(stream, ImageEdits.None, 512);
        return thumbnail;
    }

    /// <summary>Reads at most <paramref name="limit"/> bytes, enough for a page's head or an image.</summary>
    private static async Task<byte[]> Limited(HttpResponseMessage response, int limit, CancellationToken cancel)
    {
        await using var body = await response.Content.ReadAsStreamAsync(cancel);
        var buffer = new byte[limit];
        var read = 0;
        int count;
        while (read < limit && (count = await body.ReadAsync(buffer.AsMemory(read, limit - read), cancel)) > 0) read += count;
        return buffer[..read];
    }
}
