using System.Runtime.InteropServices.WindowsRuntime;
using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Windows.Graphics.Imaging;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Streams;

namespace Buccanet.Windows.Features.Media;

/// <summary>A file the core refused to take: larger than an attachment may be, or in a form it cannot prepare.</summary>
public sealed class MediaTooLargeException(string name) : Exception(name);

/// <summary>
/// Prepares what the person picked with the platform's own encoders, off the main thread: pictures turned, cropped,
/// drawn on, scaled to 1600 px (3000 in HD) and encoded as JPEG at 80%; videos transcoded to H.264 within 16 MB; a
/// thumbnail of 8 KB at most; sizes and durations.
/// </summary>
public static class MediaPreparation
{
    public static AttachmentKind KindOf(string contentType) => contentType switch
    {
        _ when contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) => AttachmentKind.Image,
        _ when contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) => AttachmentKind.Video,
        _ when contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) => AttachmentKind.Audio,
        _ => AttachmentKind.File,
    };

    public static Task<AttachmentDraft> PrepareAsync(StorageFile file, ImageEdits edits) => Task.Run(async () => KindOf(file.ContentType) switch
    {
        AttachmentKind.Image => await ImageAsync(file, edits),
        AttachmentKind.Video => await VideoAsync(file),
        var kind => await FileAsync(file, kind),
    });

    private static async Task<AttachmentDraft> ImageAsync(StorageFile file, ImageEdits edits)
    {
        using var source = await file.OpenReadAsync();
        var (jpeg, width, height, thumbnail) = await EncodePicture(source, edits);
        return new AttachmentDraft(AttachmentKind.Image, "image/jpeg", Path.ChangeExtension(file.Name, ".jpg"), jpeg, width, height, null, [], thumbnail);
    }

    /// <summary>Encodes a picture with the person's edits, and its thumbnail; returns the JPEG bytes and the final size.</summary>
    public static async Task<(byte[] Jpeg, uint Width, uint Height, byte[] Thumbnail)> EncodePicture(IRandomAccessStream source, ImageEdits edits, int? side = null)
    {
        var decoder = await BitmapDecoder.CreateAsync(source);
        using var upright = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, new BitmapTransform(), ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
        var longest = side ?? (edits.Hd ? MediaRules.HdSide : MediaRules.StandardSide);
        var turned = edits.QuarterTurns % 2 == 1;
        var (rotatedWidth, rotatedHeight) = turned ? ((uint)upright.PixelHeight, (uint)upright.PixelWidth) : ((uint)upright.PixelWidth, (uint)upright.PixelHeight);
        var crop = edits.Crop.Pixels(rotatedWidth, rotatedHeight);
        var scale = Math.Min(1.0, (double)longest / Math.Max(crop.Width, crop.Height));
        using var drawn = await Turned(upright, edits.QuarterTurns, scale);
        Draw(drawn, edits.Strokes);
        var bounds = edits.Crop.Pixels((uint)drawn.PixelWidth, (uint)drawn.PixelHeight);
        var jpeg = await Jpeg(drawn, bounds, MediaRules.JpegQuality, null);
        var thumbnail = await Thumbnail(drawn, bounds);
        return (jpeg, bounds.Width, bounds.Height, thumbnail);
    }

    /// <summary>Scales then turns a picture in one encoding pass, which the encoder applies in that order.</summary>
    private static async Task<SoftwareBitmap> Turned(SoftwareBitmap upright, int quarterTurns, double scale)
    {
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.BmpEncoderId, stream);
        encoder.SetSoftwareBitmap(upright);
        encoder.BitmapTransform.ScaledWidth = (uint)Math.Max(1, Math.Round(upright.PixelWidth * scale));
        encoder.BitmapTransform.ScaledHeight = (uint)Math.Max(1, Math.Round(upright.PixelHeight * scale));
        encoder.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;
        encoder.BitmapTransform.Rotation = (((quarterTurns % 4) + 4) % 4) switch
        {
            1 => BitmapRotation.Clockwise90Degrees,
            2 => BitmapRotation.Clockwise180Degrees,
            3 => BitmapRotation.Clockwise270Degrees,
            _ => BitmapRotation.None,
        };
        await encoder.FlushAsync();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        return await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
    }

    private static void Draw(SoftwareBitmap bitmap, IReadOnlyList<Stroke> strokes)
    {
        if (strokes.Count == 0) return;
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyToBuffer(pixels.AsBuffer());
        StrokeRasterizer.Draw(pixels, bitmap.PixelWidth, bitmap.PixelHeight, strokes);
        bitmap.CopyFromBuffer(pixels.AsBuffer());
    }

    private static async Task<byte[]> Jpeg(SoftwareBitmap bitmap, (uint X, uint Y, uint Width, uint Height) bounds, double quality, (uint Width, uint Height)? scaled)
    {
        using var output = new InMemoryRandomAccessStream();
        var settings = new BitmapPropertySet { { "ImageQuality", new BitmapTypedValue(quality, global::Windows.Foundation.PropertyType.Single) } };
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output, settings);
        encoder.SetSoftwareBitmap(bitmap);
        if (scaled is { } size)
        {
            var factor = (double)size.Width / bounds.Width;
            encoder.BitmapTransform.ScaledWidth = (uint)Math.Max(1, Math.Round(bitmap.PixelWidth * factor));
            encoder.BitmapTransform.ScaledHeight = (uint)Math.Max(1, Math.Round(bitmap.PixelHeight * factor));
            encoder.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;
            bounds = ((uint)(bounds.X * factor), (uint)(bounds.Y * factor), size.Width, size.Height);
        }
        encoder.BitmapTransform.Bounds = new BitmapBounds { X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height };
        await encoder.FlushAsync();
        return await Bytes(output);
    }

    /// <summary>A small JPEG of the picture, made smaller until it fits in 8 KB.</summary>
    private static async Task<byte[]> Thumbnail(SoftwareBitmap bitmap, (uint X, uint Y, uint Width, uint Height) bounds)
    {
        foreach (var (side, quality) in new[] { (MediaRules.ThumbnailSide, 0.6), (64, 0.5), (40, 0.4) })
        {
            var (width, height) = MediaRules.Fit(bounds.Width, bounds.Height, side);
            var bytes = await Jpeg(bitmap, bounds, quality, (width, height));
            if (bytes.Length <= MediaRules.ThumbnailBytes) return bytes;
        }
        return [];
    }

    private static async Task<AttachmentDraft> VideoAsync(StorageFile file)
    {
        var properties = await file.Properties.GetVideoPropertiesAsync();
        var duration = properties.Duration;
        var (width, height) = MediaRules.Fit(properties.Width, properties.Height, 1280);
        var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p);
        profile.Video.Width = width - width % 2;
        profile.Video.Height = height - height % 2;
        profile.Video.Bitrate = MediaRules.VideoBitrate(duration, BuccanetFfiMethods.AttachmentMaxBytes());
        profile.Audio.Bitrate = 128_000;
        var bytes = await TranscodeAsync(file, profile);
        var thumbnail = await VideoThumbnail(file);
        return new AttachmentDraft(AttachmentKind.Video, "video/mp4", Path.ChangeExtension(file.Name, ".mp4"), bytes, profile.Video.Width, profile.Video.Height, (ulong)duration.TotalMilliseconds, [], thumbnail);
    }

    /// <summary>
    /// Transcodes into a stream the app owns, so the bytes are read from it at once. A file written by the transcoder
    /// stays open in its sink for a moment after the transcode ends, and reading it then fails.
    /// </summary>
    private static async Task<byte[]> TranscodeAsync(StorageFile file, MediaEncodingProfile profile)
    {
        using var source = await file.OpenReadAsync();
        using var destination = new InMemoryRandomAccessStream();
        var transcoder = new MediaTranscoder { HardwareAccelerationEnabled = true };
        var prepared = await transcoder.PrepareStreamTranscodeAsync(source, destination, profile);
        if (!prepared.CanTranscode) throw new MediaTooLargeException(file.Name);
        await prepared.TranscodeAsync();
        if (destination.Size > BuccanetFfiMethods.AttachmentMaxBytes()) throw new MediaTooLargeException(file.Name);
        destination.Seek(0);
        var buffer = await destination.ReadAsync(new global::Windows.Storage.Streams.Buffer((uint)destination.Size), (uint)destination.Size, InputStreamOptions.None);
        return buffer.ToArray();
    }

    private static async Task<byte[]> VideoThumbnail(StorageFile file)
    {
        using var frame = await file.GetThumbnailAsync(ThumbnailMode.VideosView, 256);
        if (frame is null) return [];
        var (_, _, _, thumbnail) = await EncodePicture(frame, ImageEdits.None, MediaRules.StandardSide);
        return thumbnail;
    }

    private static async Task<AttachmentDraft> FileAsync(StorageFile file, AttachmentKind kind)
    {
        var size = (await file.GetBasicPropertiesAsync()).Size;
        if (size == 0 || size > BuccanetFfiMethods.AttachmentMaxBytes()) throw new MediaTooLargeException(file.Name);
        var bytes = await File.ReadAllBytesAsync(file.Path);
        ulong? duration = null;
        if (kind == AttachmentKind.Audio) duration = (ulong)(await file.Properties.GetMusicPropertiesAsync()).Duration.TotalMilliseconds;
        var mime = string.IsNullOrEmpty(file.ContentType) ? "application/octet-stream" : file.ContentType;
        return new AttachmentDraft(kind, mime, file.Name, bytes, null, null, duration, [], []);
    }

    private static async Task<byte[]> Bytes(IRandomAccessStream stream)
    {
        using var reader = new DataReader(stream.GetInputStreamAt(0));
        await reader.LoadAsync((uint)stream.Size);
        var bytes = new byte[stream.Size];
        reader.ReadBytes(bytes);
        return bytes;
    }
}
