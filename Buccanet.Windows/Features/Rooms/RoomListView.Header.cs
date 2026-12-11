using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Actions;
using Buccanet.Windows.Features.Settings;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>The list's header: a new room, joining from a link, and the menu with starred messages and settings.</summary>
public sealed partial class RoomListView
{
    private async void OnNewRoom(object sender, RoutedEventArgs e)
    {
        var title = new TextBox { Header = Strings.Get("RoomName"), MaxLength = 100 };
        var approval = new ToggleSwitch { Header = Strings.Get("ApproveJoins"), IsOn = true };
        var body = new StackPanel { Spacing = 12, Children = { title, approval } };
        if (!await Dialogs.Ask(XamlRoot, Strings.Get("NewRoom"), body, Strings.Get("Create"))) return;
        NewRoomButton.IsEnabled = false;
        try
        {
            var room = await Session.CreateRoomAsync(title.Text, approval.IsOn);
            Select(room.RoomId);
            Choose(room.RoomId, null);
        }
        catch (Exception error)
        {
            _context!.ShowNotice(Strings.Failure(error));
        }
        finally
        {
            NewRoomButton.IsEnabled = true;
        }
    }

    private async void OnJoin(object sender, RoutedEventArgs e)
    {
        var link = await Dialogs.Prompt(XamlRoot, Strings.Get("JoinRoom"), Strings.Get("InviteLink"), Strings.Get("AskToJoin"));
        if (link is null) return;
        JoinButton.IsEnabled = false;
        try
        {
            await Session.JoinAsync(link);
        }
        catch (Exception error)
        {
            _context!.ShowNotice(Strings.Failure(error));
        }
        finally
        {
            JoinButton.IsEnabled = true;
        }
    }

    private void BuildMoreMenu()
    {
        var starred = new MenuFlyoutItem { Text = Strings.Get("StarredMessages"), Icon = new FontIcon { Glyph = Glyphs.Star } };
        starred.Click += async (_, _) =>
        {
            var chosen = await StarredDialog.ShowAsync(_context!, XamlRoot, roomId: null);
            if (chosen is { } message) Choose(message.RoomId, message.Id);
        };
        var keep = new ToggleMenuFlyoutItem { Text = Strings.Get("KeepArchived"), IsChecked = Session.Rooms.KeepArchived };
        keep.Click += (_, _) => _context!.Try(async () =>
        {
            await Session.Client.SetKeepArchived(keep.IsChecked);
            Session.Rooms.KeepArchived = keep.IsChecked;
        });
        MoreMenu.Opening += (_, _) => keep.IsChecked = Session.Rooms.KeepArchived;
        var privacy = new MenuFlyoutItem { Text = Strings.Get("Privacy"), Icon = new FontIcon { Glyph = Glyphs.Lock } };
        privacy.Click += async (_, _) => await PrivacyDialog.ShowAsync(_context!, XamlRoot);
        MoreMenu.Items.Add(starred);
        MoreMenu.Items.Add(keep);
        MoreMenu.Items.Add(privacy);
    }
}
