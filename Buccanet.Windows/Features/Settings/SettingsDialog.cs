using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Settings;

/// <summary>The app's settings: link previews, archived rooms, the profile photo, notifications and privacy.</summary>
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
        var photo = Open("ProfilePhoto", dialog, () => ChangePhotoAsync(context));
        var shortcuts = Open("KeyboardShortcuts", dialog, () => ShortcutsDialog.ShowAsync(root));
        dialog.Content = new StackPanel { Spacing = 12, Width = 380, Children = { previews, previewsNote, keep, photo, notifications, privacy, shortcuts } };
        await dialog.ShowAsync();
    }

    /// <summary>A picture cropped to a square under 64 KB becomes the person's photo, shown as Privacy allows.</summary>
    private static async Task ChangePhotoAsync(ShellContext context)
    {
        if (await Media.SquarePhotoPicker.PickAsync(context) is not { } jpeg) return;
        context.Try(async () =>
        {
            await context.Session.Client.SetPhoto(jpeg);
            context.ShowNotice(Strings.Get("ProfilePhotoChanged"));
        });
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
