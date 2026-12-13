using Microsoft.Win32;
using Windows.UI.Notifications;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// The notifications Windows keeps for the app: the Windows App SDK registers an unpackaged app under an id of its
/// own, which the registry names beside the app's display name.
/// </summary>
public static class ToastHistory
{
    public static IReadOnlyList<string> Texts()
    {
        try
        {
            return Ids().SelectMany(id => ToastNotificationManager.History.GetHistory(id)).Select(toast => toast.Content.GetXml()).ToList();
        }
        catch (Exception error)
        {
            return [$"unreadable: {error.GetType().Name}"];
        }
    }

    private static IEnumerable<string> Ids()
    {
        using var ids = Registry.CurrentUser.OpenSubKey(@"Software\Classes\AppUserModelId");
        if (ids is null) yield break;
        foreach (var id in ids.GetSubKeyNames())
        {
            using var key = ids.OpenSubKey(id);
            if ((key?.GetValue("DisplayName") as string)?.Contains("Buccanet") == true) yield return id;
        }
    }
}
