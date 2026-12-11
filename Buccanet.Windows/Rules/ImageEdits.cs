namespace Buccanet.Windows.Rules;

/// <summary>A point on a picture, in fractions of its width and height, so it holds at any size.</summary>
public readonly record struct UnitPoint(double X, double Y);

/// <summary>A line drawn on a picture: its colour as BGRA bytes, its width as a fraction of the picture's width.</summary>
public sealed record Stroke(IReadOnlyList<UnitPoint> Points, byte Blue, byte Green, byte Red, double Width);

/// <summary>A crop, in fractions of the picture after rotation.</summary>
public readonly record struct UnitRect(double X, double Y, double Width, double Height)
{
    public static readonly UnitRect Whole = new(0, 0, 1, 1);

    public bool IsWhole => X <= 0 && Y <= 0 && Width >= 1 && Height >= 1;

    /// <summary>The crop in pixels of a picture of this size, at least one pixel wide and high.</summary>
    public (uint X, uint Y, uint Width, uint Height) Pixels(uint width, uint height)
    {
        var x = (uint)Math.Clamp(Math.Round(X * width), 0, width - 1);
        var y = (uint)Math.Clamp(Math.Round(Y * height), 0, height - 1);
        var w = (uint)Math.Clamp(Math.Round(Width * width), 1, width - x);
        var h = (uint)Math.Clamp(Math.Round(Height * height), 1, height - y);
        return (x, y, w, h);
    }

    /// <summary>The largest centred square, as a room photo takes.</summary>
    public static UnitRect CentredSquare(uint width, uint height)
    {
        if (width == 0 || height == 0) return Whole;
        return width > height
            ? new UnitRect((1 - (double)height / width) / 2, 0, (double)height / width, 1)
            : new UnitRect(0, (1 - (double)width / height) / 2, 1, (double)width / height);
    }
}

/// <summary>What the person did to a picture before sending: turned it, cropped it, drew on it, chose HD.</summary>
public sealed record ImageEdits(int QuarterTurns, UnitRect Crop, IReadOnlyList<Stroke> Strokes, bool Hd)
{
    public static readonly ImageEdits None = new(0, UnitRect.Whole, [], false);
}

/// <summary>Draws strokes into a picture's BGRA pixels with round ends, so a drawing goes out at full resolution.</summary>
public static class StrokeRasterizer
{
    public static void Draw(byte[] bgra, int width, int height, IEnumerable<Stroke> strokes)
    {
        foreach (var stroke in strokes)
        {
            var radius = Math.Max(1.0, stroke.Width * width / 2);
            var points = stroke.Points.Select(p => (X: p.X * width, Y: p.Y * height)).ToList();
            if (points.Count == 1) points.Add(points[0]);
            for (var i = 1; i < points.Count; i++) Segment(bgra, width, height, points[i - 1], points[i], radius, stroke);
        }
    }

    private static void Segment(byte[] bgra, int width, int height, (double X, double Y) a, (double X, double Y) b, double radius, Stroke stroke)
    {
        var minX = (int)Math.Max(0, Math.Floor(Math.Min(a.X, b.X) - radius));
        var maxX = (int)Math.Min(width - 1, Math.Ceiling(Math.Max(a.X, b.X) + radius));
        var minY = (int)Math.Max(0, Math.Floor(Math.Min(a.Y, b.Y) - radius));
        var maxY = (int)Math.Min(height - 1, Math.Ceiling(Math.Max(a.Y, b.Y) + radius));
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                if (Distance(x + 0.5, y + 0.5, a, b) > radius) continue;
                var at = (y * width + x) * 4;
                bgra[at] = stroke.Blue;
                bgra[at + 1] = stroke.Green;
                bgra[at + 2] = stroke.Red;
                bgra[at + 3] = 255;
            }
        }
    }

    /// <summary>The distance from a pixel's centre to the segment between two points.</summary>
    public static double Distance(double px, double py, (double X, double Y) a, (double X, double Y) b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var length = dx * dx + dy * dy;
        var t = length == 0 ? 0 : Math.Clamp(((px - a.X) * dx + (py - a.Y) * dy) / length, 0, 1);
        var cx = a.X + t * dx - px;
        var cy = a.Y + t * dy - py;
        return Math.Sqrt(cx * cx + cy * cy);
    }
}
