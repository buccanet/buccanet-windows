using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Settings;

/// <summary>
/// What this device shares: typing and read receipts, each reciprocal, and who sees the person's online status and
/// profile photo, among everyone, their contacts or nobody. The core keeps to the choice in what it sends.
/// </summary>
public static class PrivacyDialog
{
    private static readonly Audience[] Audiences = [Audience.Everyone, Audience.Contacts, Audience.Nobody];

    public static async Task ShowAsync(ShellContext context, XamlRoot root)
    {
        var current = await context.Session.Client.Privacy();
        var typing = Switch("PrivacyTyping", current.ShareTyping, "privacy-typing");
        var read = Switch("PrivacyRead", current.ShareRead, "privacy-read");
        var note = new TextBlock { Text = Strings.Get("PrivacyNote"), Style = (Style)Application.Current.Resources["SecondaryTextStyle"], TextWrapping = TextWrapping.Wrap };
        var presence = Choices("PrivacyPresence", "presence", current.Presence);
        var photo = Choices("PrivacyPhoto", "photo", current.Photo);
        var body = new StackPanel { Spacing = 12, Width = 400, Children = { typing, read, note, presence, photo } };
        if (!await Dialogs.Ask(root, Strings.Get("Privacy"), new ScrollViewer { Content = body, MaxHeight = 560 }, Strings.Get("Save"))) return;
        context.Try(() => context.Session.Client.SetPrivacy(new Privacy(typing.IsOn, read.IsOn, Chosen(presence), Chosen(photo))));
    }

    private static ToggleSwitch Switch(string key, bool on, string id)
    {
        var toggle = new ToggleSwitch { Header = Strings.Get(key), IsOn = on };
        AutomationProperties.SetAutomationId(toggle, id);
        return toggle;
    }

    /// <summary>The three audiences for one thing shared, each with a line saying what it does.</summary>
    private static RadioButtons Choices(string key, string subject, Audience current)
    {
        var group = new RadioButtons { Header = Strings.Get(key) };
        AutomationProperties.SetAutomationId(group, "privacy-" + subject);
        foreach (var audience in Audiences) group.Items.Add(Choice(subject, audience));
        group.SelectedIndex = Array.IndexOf(Audiences, current);
        return group;
    }

    private static RadioButton Choice(string subject, Audience audience)
    {
        var title = Strings.Get("Audience" + audience);
        var detail = Strings.Get($"Privacy{char.ToUpperInvariant(subject[0])}{subject[1..]}{audience}");
        var content = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = title },
                new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["SecondaryTextStyle"] },
            },
        };
        var choice = new RadioButton { Content = content };
        AutomationProperties.SetAutomationId(choice, $"privacy-{subject}-{audience.ToString().ToLowerInvariant()}");
        AutomationProperties.SetName(choice, $"{title}. {detail}");
        return choice;
    }

    private static Audience Chosen(RadioButtons group) => Audiences[Math.Max(0, group.SelectedIndex)];
}
