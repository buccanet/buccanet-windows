using Microsoft.UI.Xaml.Controls.Primitives;

namespace Buccanet.Windows.Design;

/// <summary>Chips that pick one choice among several: checking one chooses it, by mouse, keyboard or UI Automation.</summary>
public static class Chips
{
    public static ToggleButton Choice(string label, bool chosen, Action choose)
    {
        var chip = new ToggleButton { Content = label, IsChecked = chosen, Style = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources["ChipStyle"] };
        chip.Checked += (_, _) =>
        {
            // The choice redraws the chips, so it runs after the chip's own event.
            if (!chosen) chip.DispatcherQueue.TryEnqueue(() => choose());
        };
        chip.Unchecked += (_, _) =>
        {
            if (chosen) chip.IsChecked = true;
        };
        return chip;
    }
}
