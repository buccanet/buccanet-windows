using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Actions;
using Buccanet.Windows.Features.Groups;
using Buccanet.Windows.Features.Settings;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>The list's header: a new room, joining from a link, and the menu with starred messages and settings.</summary>
public sealed partial class RoomListView
{
    private async void OnNewRoom(object sender, RoutedEventArgs e) => await NewGroupAsync();

    /// <summary>The main action: a new group, starting with the people picker.</summary>
    public async Task NewGroupAsync()
    {
        if (_context is null || await NewGroupDialog.ShowAsync(_context, XamlRoot) is not { } room) return;
        Select(room.RoomId);
        Choose(room.RoomId, null);
    }

    private async void OnJoin(object sender, RoutedEventArgs e)
    {
        if (await JoinDialog.ShowAsync(Session, XamlRoot) is not { } chosen) return;
        if (chosen.Seen.Joined)
        {
            Select(chosen.Seen.RoomId);
            Choose(chosen.Seen.RoomId, null);
            return;
        }
        JoinButton.IsEnabled = false;
        try
        {
            await Session.JoinAsync(chosen.Link, chosen.Seen.Approval);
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
        starred.Click += async (_, _) => await ShowStarredAsync();
        var settings = new MenuFlyoutItem { Text = Strings.Get("Settings"), Icon = new FontIcon { Glyph = Glyphs.Settings } };
        settings.Click += async (_, _) => await SettingsDialog.ShowAsync(_context!, XamlRoot);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(starred, "menu-starred");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(settings, "menu-settings");
        MoreMenu.Items.Add(starred);
        MoreMenu.Items.Add(settings);
    }

    public async Task ShowStarredAsync()
    {
        var chosen = await StarredDialog.ShowAsync(_context!, XamlRoot, roomId: null);
        if (chosen is { } message) Choose(message.RoomId, message.Id);
    }

    /// <summary>Shows the main list or the archive, as the navigation asks.</summary>
    public void ShowArchive(bool archive)
    {
        if (_archive == archive) return;
        _archive = archive;
        _chipsShown = "";
        Sync();
    }

    /// <summary>Opens the room before (-1) or after (+1) the open one in the list, for Alt+Up and Alt+Down.</summary>
    public void Step(int direction)
    {
        if (_items.Count == 0) return;
        var index = _items.ToList().FindIndex(item => item.Id == _selectedId);
        var next = Math.Clamp(index < 0 ? 0 : index + direction, 0, _items.Count - 1);
        Rooms.SelectedItem = _items[next];
        Rooms.ScrollIntoView(_items[next]);
    }
}
