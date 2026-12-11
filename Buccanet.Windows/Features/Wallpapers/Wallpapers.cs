using System.Text.Json;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Wallpapers;

/// <summary>A colour for light and one for dark, so a choice holds in both themes.</summary>
public sealed record ThemedColour(string Id, string Light, string Dark);

/// <summary>A room's look on this device: its wallpaper and the colour of the person's bubbles.</summary>
public sealed record RoomLook(string? Wallpaper, string? Bubble);

/// <summary>
/// Per room wallpapers and bubble colours, kept on this device only. Every wallpaper stays quiet and every bubble
/// colour keeps text readable in its theme, so contrast holds on every wallpaper.
/// </summary>
public static class Wallpapers
{
    public static readonly ThemedColour[] Backgrounds =
    [
        new("sand", "#F4EFE6", "#1F1C18"),
        new("mint", "#E7F3EE", "#15201C"),
        new("sky", "#E6EEF7", "#151B24"),
        new("lilac", "#EFEAF6", "#1C1824"),
        new("rose", "#F7E9EC", "#241719"),
        new("slate", "#E9EBEE", "#17191C"),
    ];

    public static readonly ThemedColour[] Bubbles =
    [
        new("green", "#D9F2C9", "#245032"),
        new("blue", "#D6E6FA", "#1F3D63"),
        new("purple", "#E6DAF7", "#3F2A63"),
        new("amber", "#FBE7C2", "#5A4214"),
        new("teal", "#CDEFEA", "#1B4C47"),
    ];

    private static Dictionary<string, RoomLook> _looks = new();
    private static string? _path;

    public static void Load(string directory)
    {
        _path = Path.Combine(directory, "wallpapers.json");
        if (!File.Exists(_path)) return;
        try
        {
            _looks = JsonSerializer.Deserialize<Dictionary<string, RoomLook>>(File.ReadAllText(_path)) ?? new();
        }
        catch (JsonException)
        {
            _looks = new();
        }
    }

    public static RoomLook Look(string roomId) => _looks.GetValueOrDefault(roomId, new RoomLook(null, null));

    public static void Save(string roomId, RoomLook look)
    {
        _looks[roomId] = look;
        if (_path is not null) File.WriteAllText(_path, JsonSerializer.Serialize(_looks));
    }

    /// <summary>Paints the layer behind a room's timeline, for the theme the layer shows now.</summary>
    public static void Apply(Panel layer, string roomId)
    {
        var chosen = Backgrounds.FirstOrDefault(colour => colour.Id == Look(roomId).Wallpaper);
        layer.Background = chosen is null ? null : Brush(chosen, layer.ActualTheme);
    }

    /// <summary>The person's bubble colour in a room, or null for the theme's own.</summary>
    public static Brush? OwnBubble(string roomId, ElementTheme theme)
    {
        var chosen = Bubbles.FirstOrDefault(colour => colour.Id == Look(roomId).Bubble);
        return chosen is null ? null : Brush(chosen, theme);
    }

    public static SolidColorBrush Brush(ThemedColour colour, ElementTheme theme) =>
        new(Parse(theme == ElementTheme.Dark ? colour.Dark : colour.Light));

    private static global::Windows.UI.Color Parse(string hex) => ColorHelper.FromArgb(
        255,
        Convert.ToByte(hex.Substring(1, 2), 16),
        Convert.ToByte(hex.Substring(3, 2), 16),
        Convert.ToByte(hex.Substring(5, 2), 16));
}
