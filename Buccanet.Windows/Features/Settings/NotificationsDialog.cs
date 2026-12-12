using Buccanet.Sdk;
using Buccanet.Windows.Features.Rooms;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Settings;

/// <summary>How direct chats and groups notify unless a room has its own level, and whether reactions do.</summary>
public static class NotificationsDialog
{
    public static async Task ShowAsync(ShellContext context, XamlRoot root)
    {
        var current = await context.Session.Client.NotificationDefaults();
        var direct = Levels("NotifyDirect", current.Direct);
        var groups = Levels("NotifyGroups", current.Groups);
        var reactions = new ToggleSwitch { Header = Strings.Get("NotifyReactions"), IsOn = current.Reactions };
        var note = new TextBlock { Text = Strings.Get("NotifyDefaultsNote"), TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["SecondaryTextStyle"] };
        var body = new ScrollViewer { MaxHeight = 520, Content = new StackPanel { Spacing = 12, Width = 380, Children = { note, direct, groups, reactions } } };
        if (!await Dialogs.Ask(root, Strings.Get("Notifications"), body, Strings.Get("Save"))) return;
        var chosen = new NotificationDefaults(NotificationLevels.All[direct.SelectedIndex], NotificationLevels.All[groups.SelectedIndex], reactions.IsOn);
        context.Try(() => context.Session.Client.SetNotificationDefaults(chosen));
    }

    private static RadioButtons Levels(string key, NotificationLevel level)
    {
        var levels = new RadioButtons { Header = Strings.Get(key) };
        foreach (var choice in NotificationLevels.All) levels.Items.Add(NotificationLevels.Label(choice));
        levels.SelectedIndex = Math.Max(0, Array.IndexOf(NotificationLevels.All, level));
        return levels;
    }
}
