using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Actions;

/// <summary>The full set of reactions with a search field, in a flyout placed so it stays on screen.</summary>
public static class EmojiPicker
{
    private static readonly FontFamily EmojiFont = new("Segoe UI Emoji");

    public static void Show(FrameworkElement anchor, Action<string> chosen)
    {
        var flyout = new Flyout { Placement = FlyoutPlacementMode.Auto };
        var search = new TextBox { PlaceholderText = Strings.Get("EmojiSearch") };
        var grid = new GridView { SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true, MaxHeight = 280 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search, Strings.Get("EmojiSearch"));
        void Fill(string query)
        {
            grid.Items.Clear();
            foreach (var emoji in EmojiCatalogue.Find(query)) grid.Items.Add(Cell(emoji));
        }
        search.TextChanged += (_, _) => Fill(search.Text);
        grid.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is TextBlock { Tag: string emoji })
            {
                flyout.Hide();
                chosen(emoji);
            }
        };
        Fill("");
        flyout.Content = new StackPanel { Width = 320, Spacing = 8, Children = { search, grid } };
        flyout.ShowAt(anchor);
        search.Focus(FocusState.Programmatic);
    }

    private static TextBlock Cell(EmojiCatalogue.Entry entry)
    {
        var cell = new TextBlock { Text = entry.Emoji, FontFamily = EmojiFont, FontSize = 22, Tag = entry.Emoji, Padding = new Thickness(4) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(cell, entry.Names.Split(' ')[0]);
        ToolTipService.SetToolTip(cell, entry.Names.Split(' ')[0]);
        return cell;
    }
}
