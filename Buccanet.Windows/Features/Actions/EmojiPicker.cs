using Buccanet.Windows.Features.Settings;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Actions;

/// <summary>
/// The emoji picker, in a light dismiss popup over the window, above the element that opened it and kept inside the
/// window: the person's recent emoji first, then the full set, with a search field. Each choice counts toward the
/// recent emoji. A popup of its own avoids flyout placement, which WinUI refuses at an element that held a flyout.
/// </summary>
public static class EmojiPicker
{
    private const double Width = 320;
    private const double Gap = 8;
    private static readonly FontFamily EmojiFont = new("Segoe UI Emoji");
    private static Popup? _open;

    /// <summary>Shows the picker above the anchor; a picker still open closes first.</summary>
    public static void Show(FrameworkElement anchor, Action<string> chosen)
    {
        if (_open is { } open) open.IsOpen = false;
        var popup = new Popup { XamlRoot = anchor.XamlRoot, IsLightDismissEnabled = true };
        var search = new TextBox { PlaceholderText = Strings.Get("EmojiSearch") };
        var grid = new GridView { SelectionMode = ListViewSelectionMode.None, MaxHeight = 280 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search, Strings.Get("EmojiSearch"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(search, "emoji-search");
        void Pick(string emoji)
        {
            popup.IsOpen = false;
            AppSettings.UsedEmoji(emoji);
            chosen(emoji);
        }
        search.TextChanged += (_, _) => Fill(grid, search.Text, Pick);
        Fill(grid, "", Pick);
        var panel = new Border
        {
            Width = Width,
            Padding = new Thickness(12),
            CornerRadius = (CornerRadius)Application.Current.Resources["CardRadius"],
            BorderThickness = new Thickness(1),
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            Background = (Brush)Application.Current.Resources["AcrylicInAppFillColorDefaultBrush"],
            Child = new StackPanel { Spacing = 8, Children = { search, grid } },
        };
        panel.KeyDown += (_, e) =>
        {
            if (e.Key != global::Windows.System.VirtualKey.Escape) return;
            e.Handled = true;
            popup.IsOpen = false;
        };
        popup.Child = panel;
        popup.Closed += (_, _) =>
        {
            if (_open == popup) _open = null;
        };
        Place(popup, panel, anchor);
        _open = popup;
        popup.IsOpen = true;
        search.Focus(FocusState.Programmatic);
    }

    /// <summary>Above the anchor when there is room, else below it, and never past the window's edges.</summary>
    private static void Place(Popup popup, FrameworkElement panel, FrameworkElement anchor)
    {
        panel.Measure(new global::Windows.Foundation.Size(Width, double.PositiveInfinity));
        var size = panel.DesiredSize;
        var window = anchor.XamlRoot.Size;
        var at = anchor.TransformToVisual(null).TransformPoint(new global::Windows.Foundation.Point(0, 0));
        var above = at.Y - size.Height - Gap;
        var top = above >= 0 ? above : Math.Min(at.Y + anchor.ActualHeight + Gap, Math.Max(0, window.Height - size.Height));
        popup.HorizontalOffset = Math.Clamp(at.X, 0, Math.Max(0, window.Width - size.Width));
        popup.VerticalOffset = top;
    }

    private static void Fill(GridView grid, string query, Action<string> pick)
    {
        grid.Items.Clear();
        var shown = new HashSet<string>();
        var recent = query.Trim().Length == 0 ? AppSettings.RecentEmoji() : [];
        foreach (var emoji in recent.Where(shown.Add)) grid.Items.Add(Cell(emoji, Strings.Get("EmojiRecent"), pick));
        foreach (var entry in EmojiCatalogue.Find(query).Where(entry => shown.Add(entry.Emoji))) grid.Items.Add(Cell(entry.Emoji, entry.Names.Split(' ')[0], pick));
    }

    /// <summary>An emoji as a button, so the mouse, the keyboard and UI Automation each pick it the same way.</summary>
    private static Button Cell(string emoji, string name, Action<string> pick)
    {
        var cell = new Button
        {
            Content = new TextBlock { Text = emoji, FontFamily = EmojiFont, FontSize = 22 },
            Style = (Style)Application.Current.Resources["IconButtonStyle"],
            Padding = new Thickness(4),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(cell, $"{emoji} {name}");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(cell, "emoji-cell");
        ToolTipService.SetToolTip(cell, name);
        cell.Click += (_, _) => pick(emoji);
        return cell;
    }
}
