using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Shell;

/// <summary>The app's own dialogs, drawn by WinUI in the window's theme: never the operating system's.</summary>
public static class Dialogs
{
    public static async Task<bool> Ask(XamlRoot root, string title, object body, string primary, bool destructive = false)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = body,
            PrimaryButtonText = primary,
            CloseButtonText = Strings.Get("Cancel"),
            DefaultButton = destructive ? ContentDialogButton.Close : ContentDialogButton.Primary,
            XamlRoot = root,
        };
        if (destructive) dialog.PrimaryButtonStyle = (Style)Application.Current.Resources["DangerButtonStyle"];
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>Shows content with a single Close button, as for details the person only reads.</summary>
    public static async Task Show(XamlRoot root, string title, object body)
    {
        var dialog = new ContentDialog { Title = title, Content = body, CloseButtonText = Strings.Get("Close"), XamlRoot = root };
        await dialog.ShowAsync();
    }

    /// <summary>Asks for one line of text in an in app form; null when the person cancels or leaves it blank.</summary>
    public static async Task<string?> Prompt(XamlRoot root, string title, string header, string primary, string initial = "")
    {
        var field = new TextBox { Header = header, Text = initial, MaxLength = 200 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(field, "prompt-text");
        field.SelectAll();
        var dialog = new ContentDialog
        {
            Title = title,
            Content = field,
            PrimaryButtonText = primary,
            CloseButtonText = Strings.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = root,
        };
        field.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = field.Text.Trim().Length > 0;
        dialog.IsPrimaryButtonEnabled = initial.Trim().Length > 0;
        return await dialog.ShowAsync() == ContentDialogResult.Primary ? field.Text.Trim() : null;
    }
}
