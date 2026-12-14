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
        var appearance = Appearance(root);
        var dialog = new ContentDialog { Title = Strings.Get("Settings"), CloseButtonText = Strings.Get("Close"), XamlRoot = root };
        var notifications = Open("Notifications", dialog, () => NotificationsDialog.ShowAsync(context, root));
        var privacy = Open("Privacy", dialog, () => PrivacyDialog.ShowAsync(context, root));
        var photo = Open("ProfilePhoto", dialog, () => ChangePhotoAsync(context));
        var shortcuts = Open("KeyboardShortcuts", dialog, () => ShortcutsDialog.ShowAsync(root));
        dialog.Content = new StackPanel { Spacing = 12, Width = 380, Children = { appearance, previews, previewsNote, keep, photo, notifications, privacy, shortcuts } };
        await dialog.ShowAsync();
    }

    private static readonly ElementTheme[] Themes = [ElementTheme.Default, ElementTheme.Light, ElementTheme.Dark];

    /// <summary>The app's appearance: the system's, light or dark, applied to the window at once and kept.</summary>
    private static RadioButtons Appearance(XamlRoot root)
    {
        var choice = new RadioButtons { Header = Strings.Get("Appearance"), MaxColumns = 3 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(choice, "appearance");
        foreach (var theme in Themes)
        {
            var item = new RadioButton { Content = Strings.Get("Appearance" + theme) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(item, "appearance-" + theme.ToString().ToLowerInvariant());
            choice.Items.Add(item);
        }
        choice.SelectedIndex = Array.IndexOf(Themes, AppSettings.Current.Theme);
        choice.SelectionChanged += (_, _) =>
        {
            var theme = Themes[Math.Max(0, choice.SelectedIndex)];
            AppSettings.Save(AppSettings.Current with { Theme = theme });
            if (root.Content is FrameworkElement window) window.RequestedTheme = theme;
        };
        return choice;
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
