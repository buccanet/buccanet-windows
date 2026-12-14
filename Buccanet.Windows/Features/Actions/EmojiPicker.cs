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
    private static Flyout? _open;

    /// <summary>
    /// Shows the picker beside the anchor, once the click that asked for it is over: a flyout shown while another one
    /// opens or closes, as the menu or the picker just used, fails. A picker still open closes first.
    /// </summary>
    public static void Show(FrameworkElement anchor, Action<string> chosen)
    {
        if (_open is { } open)
        {
            void Again(object? sender, object args)
            {
                open.Closed -= Again;
                Show(anchor, chosen);
            }
            open.Closed += Again;
            open.Hide();
            return;
        }
        anchor.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            try
            {
                Open(anchor, chosen);
            }
            catch (Exception error)
            {
                // The picker did not open; the person can ask again, and the log keeps why.
                Core.ErrorLog.Write(error);
                _open = null;
            }
        });
    }

    private static void Open(FrameworkElement anchor, Action<string> chosen)
    {
        var flyout = new Flyout { Placement = FlyoutPlacementMode.Auto };
        _open = flyout;
        flyout.Closed += (_, _) =>
        {
            if (_open == flyout) _open = null;
        };
        var search = new TextBox { PlaceholderText = Strings.Get("EmojiSearch") };
        var grid = new GridView { SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true, MaxHeight = 280 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search, Strings.Get("EmojiSearch"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(search, "emoji-search");
        search.TextChanged += (_, _) => Fill(grid, search.Text);
        grid.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is not TextBlock { Tag: string emoji }) return;
            flyout.Hide();
            AppSettings.UsedEmoji(emoji);
            chosen(emoji);
        };
        Fill(grid, "");
        flyout.Content = new StackPanel { Width = 320, Spacing = 8, Children = { search, grid } };
        flyout.ShowAt(anchor);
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
