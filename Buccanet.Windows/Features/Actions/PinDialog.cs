using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Actions;

/// <summary>Asks how long a message stays pinned: 24 hours, 7 days or 30 days.</summary>
public static class PinDialog
{
    public static async Task<TimeSpan?> ChooseAsync(XamlRoot root)
    {
        var choices = new RadioButtons { Header = Strings.Get("PinFor"), SelectedIndex = 1 };
        choices.Items.Add(Strings.Get("Pin24Hours"));
        choices.Items.Add(Strings.Get("Pin7Days"));
        choices.Items.Add(Strings.Get("Pin30Days"));
        if (!await Dialogs.Ask(root, Strings.Get("PinTitle"), choices, Strings.Get("ActionPin"))) return null;
        return RoomRules.PinChoices[Math.Max(0, choices.SelectedIndex)];
    }
}
