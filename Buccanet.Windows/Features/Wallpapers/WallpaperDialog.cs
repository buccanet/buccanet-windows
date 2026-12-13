using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Wallpapers;

/// <summary>Chooses a room's wallpaper and bubble colour with a live preview of two bubbles on it.</summary>
public static class WallpaperDialog
{
    public static async Task<bool> ShowAsync(XamlRoot root, string roomId, ElementTheme theme)
    {
        var look = Wallpapers.Look(roomId);
        var preview = new Grid { Height = 140, CornerRadius = new CornerRadius(8), Padding = new Thickness(12), RequestedTheme = theme };
        var theirs = Bubble(Strings.Get("WallpaperPreviewOther"), HorizontalAlignment.Left, (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"]);
        var mine = Bubble(Strings.Get("WallpaperPreviewOwn"), HorizontalAlignment.Right, null);
        preview.Children.Add(new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { theirs, mine } });
        var walls = Choices(Wallpapers.Backgrounds, look.Wallpaper, "WallpaperNone");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(walls, "wallpapers");
        var bubbles = Choices(Wallpapers.Bubbles, look.Bubble, "BubbleDefault");
        void Show()
        {
            var wall = Pick(Wallpapers.Backgrounds, walls.SelectedIndex);
            var bubble = Pick(Wallpapers.Bubbles, bubbles.SelectedIndex);
            preview.Background = wall is null ? (Brush)Application.Current.Resources["SolidBackgroundFillColorBaseBrush"] : Wallpapers.Brush(wall, theme);
            mine.Background = bubble is null ? (Brush)Application.Current.Resources["BubbleOwnBrush"] : Wallpapers.Brush(bubble, theme);
        }
        walls.SelectionChanged += (_, _) => Show();
        bubbles.SelectionChanged += (_, _) => Show();
        Show();
        var body = new StackPanel { Spacing = 12, Width = 380, Children = { preview, walls, bubbles } };
        if (!await Dialogs.Ask(root, Strings.Get("WallpaperTitle"), body, Strings.Get("Save"))) return false;
        Wallpapers.Save(roomId, new RoomLook(Pick(Wallpapers.Backgrounds, walls.SelectedIndex)?.Id, Pick(Wallpapers.Bubbles, bubbles.SelectedIndex)?.Id));
        return true;
    }

    private static Border Bubble(string text, HorizontalAlignment side, Brush? background) => new()
    {
        Child = new TextBlock { Text = text },
        Padding = new Thickness(12, 6, 12, 6),
        CornerRadius = new CornerRadius(12),
        HorizontalAlignment = side,
        Background = background,
    };

    private static RadioButtons Choices(ThemedColour[] colours, string? chosen, string noneKey)
    {
        var choices = new RadioButtons { MaxColumns = 4 };
        choices.Items.Add(Strings.Get(noneKey));
        foreach (var colour in colours) choices.Items.Add(Strings.Get("Colour_" + colour.Id));
        var index = Array.FindIndex(colours, colour => colour.Id == chosen);
        choices.SelectedIndex = index < 0 ? 0 : index + 1;
        return choices;
    }

    private static ThemedColour? Pick(ThemedColour[] colours, int index) => index <= 0 ? null : colours[index - 1];
}
