using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Design;

/// <summary>
/// Icons whose ink sits off the centre of their glyph box, moved by the optical offsets of the design tokens. The
/// offsets are set for a 16 pixel glyph and grow with the glyph.
/// </summary>
public static class Optics
{
    private const double TokenSize = 16;

    private static readonly Dictionary<string, string> Corrected = new()
    {
        [Glyphs.Play] = "PlayGlyphOffset",
        [Glyphs.Send] = "SendGlyphOffset",
    };

    /// <summary>A font icon, moved to look centred when its glyph needs it.</summary>
    public static FontIcon Icon(string glyph, double size)
    {
        var icon = new FontIcon { Glyph = glyph, FontSize = size };
        if (!Corrected.TryGetValue(glyph, out var token)) return icon;
        var scale = size / TokenSize;
        icon.RenderTransform = new TranslateTransform { X = Token(token + "X") * scale, Y = Token(token + "Y") * scale };
        return icon;
    }

    /// <summary>Lifts a count badge's number to the optical centre; a dot badge keeps its own size.</summary>
    public static void Badge(InfoBadge badge)
    {
        if (badge.Value >= 0) badge.Padding = (Thickness)Application.Current.Resources["BadgeValuePadding"];
        else badge.ClearValue(Control.PaddingProperty);
    }

    private static double Token(string key) => (double)Application.Current.Resources[key];
}
