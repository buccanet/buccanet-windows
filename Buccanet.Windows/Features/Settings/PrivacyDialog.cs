using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Settings;

/// <summary>What this device shares: typing, read positions and presence, each reciprocal.</summary>
public static class PrivacyDialog
{
    public static async Task ShowAsync(ShellContext context, XamlRoot root)
    {
        var current = await context.Session.Client.Privacy();
        var typing = Switch("PrivacyTyping", current.ShareTyping);
        var read = Switch("PrivacyRead", current.ShareRead);
        var presence = Switch("PrivacyPresence", current.SharePresence);
        var note = new TextBlock { Text = Strings.Get("PrivacyNote"), Style = (Style)Application.Current.Resources["SecondaryTextStyle"], TextWrapping = TextWrapping.Wrap };
        var body = new StackPanel { Spacing = 12, Children = { typing, read, presence, note } };
        if (!await Dialogs.Ask(root, Strings.Get("Privacy"), body, Strings.Get("Save"))) return;
        context.Try(() => context.Session.Client.SetPrivacy(new Privacy(typing.IsOn, read.IsOn, presence.IsOn)));
    }

    private static ToggleSwitch Switch(string key, bool on) => new() { Header = Strings.Get(key), IsOn = on };
}
