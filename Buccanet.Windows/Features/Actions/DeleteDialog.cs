using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Actions;

public enum DeleteChoice
{
    None,
    ForMe,
    ForEveryone,
}

/// <summary>Asks in the app how to delete: for the person only, or for everyone when the message allows it.</summary>
public static class DeleteDialog
{
    public static async Task<DeleteChoice> ChooseAsync(XamlRoot root, bool forEveryone, int count)
    {
        var dialog = new ContentDialog
        {
            Title = count == 1 ? Strings.Get("DeleteTitle") : Strings.Format("DeleteTitleMany", count),
            Content = new TextBlock { Text = Strings.Get(forEveryone ? "DeleteBodyEveryone" : "DeleteBodyMe"), TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = Strings.Get("DeleteForMe"),
            CloseButtonText = Strings.Get("Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = root,
        };
        if (forEveryone)
        {
            dialog.SecondaryButtonText = Strings.Get("DeleteForEveryone");
            dialog.SecondaryButtonStyle = (Style)Application.Current.Resources["DangerButtonStyle"];
        }
        return await dialog.ShowAsync() switch
        {
            ContentDialogResult.Primary => DeleteChoice.ForMe,
            ContentDialogResult.Secondary => DeleteChoice.ForEveryone,
            _ => DeleteChoice.None,
        };
    }
}
