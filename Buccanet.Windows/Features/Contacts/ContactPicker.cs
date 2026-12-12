using Buccanet.Windows.Core;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Contacts;

/// <summary>Chooses one person to share in a room as a contact card.</summary>
public static class ContactPicker
{
    public static async Task<string?> ChooseOneAsync(Session session, XamlRoot root)
    {
        var picker = new PeoplePicker(several: false);
        var dialog = new ContentDialog
        {
            Title = Strings.Get("ShareContactTitle"),
            Content = picker.View,
            PrimaryButtonText = Strings.Get("ShareContactSend"),
            CloseButtonText = Strings.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
            XamlRoot = root,
        };
        picker.ChoiceChanged += () => dialog.IsPrimaryButtonEnabled = picker.Chosen.Count == 1;
        picker.Load(session);
        return await dialog.ShowAsync() == ContentDialogResult.Primary ? picker.Chosen.FirstOrDefault() : null;
    }
}
