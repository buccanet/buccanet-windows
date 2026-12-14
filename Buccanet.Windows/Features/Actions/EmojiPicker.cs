using Buccanet.Windows.Features.Settings;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Actions;

/// <summary>
/// The emoji picker, in a flyout placed so it stays on screen: the person's recent emoji first, then the full set,
/// with a search field. Each choice counts toward the recent emoji.
/// </summary>
public static class EmojiPicker
{
    private static readonly FontFamily EmojiFont = new("Segoe UI Emoji");
    private static Flyout? _picker;

    /// <summary>
    /// Shows the picker beside the anchor. One picker serves the whole window and opens over the window's root at the
    /// anchor's place: WinUI refuses to show a new flyout at an element that already held one, as a bubble its menu or
    /// the emoji button the picker before. A picker still open closes first.
    /// </summary>
    public static void Show(FrameworkElement anchor, Action<string> chosen)
    {
        var picker = _picker ??= new Flyout { Placement = FlyoutPlacementMode.Auto };
        if (picker.IsOpen)
        {
            void Again(object? sender, object args)
            {
                picker.Closed -= Again;
                Show(anchor, chosen);
            }
            picker.Closed += Again;
            picker.Hide();
            return;
        }
        try
        {
            Open(picker, anchor, chosen);
        }
        catch (Exception error)
        {
            // The picker did not open; the person can ask again, and the log keeps why.
            Core.ErrorLog.Write(error);
        }
    }

    private static void Open(Flyout picker, FrameworkElement anchor, Action<string> chosen)
    {
        var search = new TextBox { PlaceholderText = Strings.Get("EmojiSearch") };
        var grid = new GridView { SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true, MaxHeight = 280 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search, Strings.Get("EmojiSearch"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(search, "emoji-search");
        search.TextChanged += (_, _) => Fill(grid, search.Text);
        grid.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is not TextBlock { Tag: string emoji }) return;
            picker.Hide();
            AppSettings.UsedEmoji(emoji);
            chosen(emoji);
        };
        Fill(grid, "");
        picker.Content = new StackPanel { Width = 320, Spacing = 8, Children = { search, grid } };
        var root = (FrameworkElement)anchor.XamlRoot.Content;
        var at = anchor.TransformToVisual(root).TransformPoint(new global::Windows.Foundation.Point(anchor.ActualWidth / 2, 0));
        picker.ShowAt(root, new FlyoutShowOptions { Position = at, Placement = FlyoutPlacementMode.Auto });
        search.Focus(FocusState.Programmatic);
    }

    private static void Fill(GridView grid, string query)
    {
        grid.Items.Clear();
        var shown = new HashSet<string>();
        var recent = query.Trim().Length == 0 ? AppSettings.RecentEmoji() : [];
        foreach (var emoji in recent.Where(shown.Add)) grid.Items.Add(Cell(emoji, Strings.Get("EmojiRecent")));
        foreach (var entry in EmojiCatalogue.Find(query).Where(entry => shown.Add(entry.Emoji))) grid.Items.Add(Cell(entry.Emoji, entry.Names.Split(' ')[0]));
    }

    private static TextBlock Cell(string emoji, string name)
    {
        var cell = new TextBlock { Text = emoji, FontFamily = EmojiFont, FontSize = 22, Tag = emoji, Padding = new Thickness(4) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(cell, $"{emoji} {name}");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(cell, "emoji-cell");
        ToolTipService.SetToolTip(cell, name);
        return cell;
    }
}
