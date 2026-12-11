namespace Buccanet.Windows.Rules;

/// <summary>Sizes and budgets for photos, videos and voice messages, as the protocol and the briefs set them.</summary>
public static class MediaRules
{
    public const int StandardSide = 1600;
    public const int HdSide = 3000;
    public const double JpegQuality = 0.8;
    public const int ThumbnailBytes = 8 * 1024;
    public const int ThumbnailSide = 96;
    public const long MaxAttachmentBytes = 16L * 1024 * 1024;
    public const int MaxAttachments = 10;
    public const int WaveformPoints = 64;
    public const int RoomPhotoBytes = 64 * 1024;
    public const int RoomPhotoSide = 512;

    /// <summary>A picture's size once its longest side is at most <paramref name="longest"/>, never enlarged.</summary>
    public static (uint Width, uint Height) Fit(uint width, uint height, int longest)
    {
        if (width == 0 || height == 0) return (width, height);
        var scale = Math.Min(1.0, (double)longest / Math.Max(width, height));
        return ((uint)Math.Max(1, Math.Round(width * scale)), (uint)Math.Max(1, Math.Round(height * scale)));
    }

    /// <summary>
    /// The size a picture reserves in a bubble before any byte arrives: its aspect ratio within the bubble's width and
    /// a height cap, with a square when the size is unknown.
    /// </summary>
    public static (double Width, double Height) BubbleBox(uint? width, uint? height, double maxWidth, double maxHeight)
    {
        if (width is not { } w || height is not { } h || w == 0 || h == 0) return (maxWidth, maxWidth);
        var ratio = (double)h / w;
        var boxWidth = maxWidth;
        var boxHeight = boxWidth * ratio;
        if (boxHeight > maxHeight)
        {
            boxHeight = maxHeight;
            boxWidth = Math.Max(maxWidth * 0.4, boxHeight / ratio);
        }
        return (Math.Round(boxWidth), Math.Round(boxHeight));
    }

    /// <summary>The video bitrate in bits per second that keeps a video of this length within 16 MB with its sound.</summary>
    public static uint VideoBitrate(TimeSpan duration, uint audioBitrate = 128_000)
    {
        var seconds = Math.Max(1.0, duration.TotalSeconds);
        var budget = MaxAttachmentBytes * 8 * 0.92 / seconds - audioBitrate;
        return (uint)Math.Clamp(budget, 150_000, 4_000_000);
    }

    /// <summary>Reduces loudness samples between 0 and 1 to at most 64 points between 0 and 255, peaks kept.</summary>
    public static byte[] Waveform(IReadOnlyList<float> levels, int points = WaveformPoints)
    {
        if (levels.Count == 0) return [];
        var count = Math.Min(points, levels.Count);
        var result = new byte[count];
        for (var i = 0; i < count; i++)
        {
            var from = i * levels.Count / count;
            var to = Math.Max(from + 1, (i + 1) * levels.Count / count);
            var peak = 0f;
            for (var j = from; j < to; j++) peak = Math.Max(peak, levels[j]);
            result[i] = (byte)Math.Round(Math.Clamp(peak, 0f, 1f) * 255);
        }
        return result;
    }

    /// <summary>A file size as people read it, in the culture's number format and its units, smallest first.</summary>
    public static string Size(ulong bytes, System.Globalization.CultureInfo culture, IReadOnlyList<string> units)
    {
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Count - 1) { value /= 1024; unit++; }
        return unit == 0 ? $"{bytes} {units[0]}" : value.ToString(value < 10 ? "0.#" : "0", culture) + " " + units[unit];
    }

    /// <summary>The share of a transfer done, between 0 and 1.</summary>
    public static double Progress(uint done, uint total) => total == 0 ? 0 : Math.Clamp((double)done / total, 0, 1);
}
