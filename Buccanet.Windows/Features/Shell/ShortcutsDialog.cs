using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Shell;

/// <summary>The keyboard shortcuts of the window, opened with Ctrl and / or from Settings.</summary>
public static class ShortcutsDialog
{
    private static readonly (string Keys, string Action)[] Shortcuts =
    [
        ("Ctrl+K", "ShortcutSearchRooms"),
        ("Ctrl+F", "ShortcutSearchRoom"),
        ("Ctrl+N", "ShortcutNewGroup"),
        ("Alt+↑", "ShortcutPreviousRoom"),
        ("Alt+↓", "ShortcutNextRoom"),
        ("Ctrl+/", "ShortcutShortcuts"),
        ("Esc", "ShortcutEscape"),
    ];

    public static async Task ShowAsync(XamlRoot root)
    {
        var grid = new Grid { ColumnSpacing = 16, RowSpacing = 8, Width = 380 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var row = 0; row < Shortcuts.Length; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var (keys, action) = Shortcuts[row];
            var key = new TextBlock { Text = keys, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] };
            var what = new TextBlock { Text = Strings.Get(action), TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetAutomationId(what, "shortcut");
            Grid.SetRow(key, row);
            Grid.SetRow(what, row);
            Grid.SetColumn(what, 1);
            grid.Children.Add(key);
            grid.Children.Add(what);
        }
        await Dialogs.Show(root, Strings.Get("KeyboardShortcuts"), grid);
    }
}
