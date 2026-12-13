using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Settings;

/// <summary>The app's settings: link previews, archived rooms, notifications and privacy.</summary>
public static class SettingsDialog
{
    public static async Task ShowAsync(ShellContext context, XamlRoot root)
    {
        var previews = new ToggleSwitch { Header = Strings.Get("LinkPreviews"), IsOn = AppSettings.Current.LinkPreviews };
        var previewsNote = Note("LinkPreviewsNote");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(previews, "settings-link-previews");
        previews.Toggled += (_, _) => AppSettings.Save(AppSettings.Current with { LinkPreviews = previews.IsOn });
        var keep = new ToggleSwitch { Header = Strings.Get("KeepArchived"), IsOn = context.Session.Rooms.KeepArchived };
        keep.Toggled += (_, _) => context.Try(async () =>
        {
            await context.Session.Client.SetKeepArchived(keep.IsOn);
            context.Session.Rooms.KeepArchived = keep.IsOn;
        });
        var dialog = new ContentDialog { Title = Strings.Get("Settings"), CloseButtonText = Strings.Get("Close"), XamlRoot = root };
        var notifications = Open("Notifications", dialog, () => NotificationsDialog.ShowAsync(context, root));
        var privacy = Open("Privacy", dialog, () => PrivacyDialog.ShowAsync(context, root));
        dialog.Content = new StackPanel { Spacing = 12, Width = 380, Children = { previews, previewsNote, keep, notifications, privacy } };
        await dialog.ShowAsync();
    }

    private static TextBlock Note(string key) =>
        new() { Text = Strings.Get(key), TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["SecondaryTextStyle"] };

    private static Button Open(string key, ContentDialog settings, Func<Task> next)
    {
        var button = new Button { Content = Strings.Get(key), HorizontalAlignment = HorizontalAlignment.Stretch };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, "settings-" + key);
        button.Click += async (_, _) =>
        {
            settings.Hide();
            await next();
        };
        return button;
    }
}
