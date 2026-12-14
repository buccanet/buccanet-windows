using Buccanet.Sdk;
using Buccanet.Windows.Features.Actions;
using Buccanet.Windows.Features.Conversation;
using Buccanet.Windows.Features.Lock;
using Buccanet.Windows.Features.Rooms;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Features.Wallpapers;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.RoomDetails;

/// <summary>The person's own choices for the room, the admin settings, and what the members shared.</summary>
public sealed partial class RoomDetailsDialog
{
    private StackPanel Personal()
    {
        var panel = Section("RoomForMe");
        var levels = new RadioButtons { Header = Strings.Get("Notifications"), MaxColumns = 2 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(levels, "room-notifications");
        foreach (var level in NotificationLevels.All) levels.Items.Add(NotificationLevels.Label(level));
        levels.SelectedIndex = Array.IndexOf(NotificationLevels.All, _room.Notifications);
        levels.SelectionChanged += (_, _) =>
        {
            if (levels.SelectedIndex >= 0) _context.Try(() => Session.Client.SetRoomNotifications(_room.RoomId, NotificationLevels.All[levels.SelectedIndex]));
        };
        var locked = new ToggleSwitch { Header = Strings.Get(IsGroup ? "RoomLocked" : "ChatLocked"), IsOn = _room.Locked };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(locked, "room-lock");
        locked.Toggled += async (_, _) =>
        {
            if (locked.IsOn == _room.Locked) return;
            if (await ChatLock.VerifyAsync(_context, locked.IsOn ? "LockReasonLock" : "LockReasonUnlock")) _context.Try(() => Session.Client.SetRoomLocked(_room.RoomId, locked.IsOn));
            else locked.IsOn = _room.Locked;
        };
        panel.Children.Add(levels);
        panel.Children.Add(NotificationSource());
        panel.Children.Add(locked);
        panel.Children.Add(Button("RoomWallpaper", async () =>
        {
            var root = _dialog.XamlRoot;
            _dialog.Hide();
            await WallpaperDialog.ShowAsync(root, _room.RoomId, root.Content is FrameworkElement shell ? shell.ActualTheme : ElementTheme.Light);
        }));
        panel.Children.Add(Button("RoomStarred", async () =>
        {
            var root = _dialog.XamlRoot;
            _dialog.Hide();
            if (await StarredDialog.ShowAsync(_context, root, _room.RoomId) is { } message) _open(message.RoomId, message.Id);
        }));
        return panel;
    }

    /// <summary>Whether the room follows the default of its category, with a way back to it once it has its own level.</summary>
    private UIElement NotificationSource()
    {
        var category = Strings.Get(RoomListPreview.IsGroup(_room) ? "NotifyGroups" : "NotifyDirect");
        if (!_room.NotificationsChosen) return new TextBlock { Text = Strings.Format("NotifyFollowsDefault", category), Style = (Style)Application.Current.Resources["MetaTextStyle"], TextWrapping = TextWrapping.Wrap };
        return Button("NotifyUseDefault", async () =>
        {
            await Session.Client.ResetRoomNotifications(_room.RoomId);
            await Session.RefreshRoomsAsync();
            _room = Session.Rooms.Find(_room.RoomId) ?? _room;
            Render();
        });
    }

    /// <summary>For admins: who writes, how long messages last, and whether new members receive the history.</summary>
    private StackPanel AdminSettings()
    {
        var panel = Section("RoomAdminSettings");
        var writers = new RadioButtons { Header = Strings.Get("RoomWhoWrites"), Items = { Strings.Get("RoomEveryoneWrites"), Strings.Get("RoomAdminsWrite") }, SelectedIndex = _room.AdminsOnly ? 1 : 0 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(writers, "who-writes");
        writers.SelectionChanged += (_, _) => Apply(new SettingsEdit(writers.SelectedIndex == 1, null, null));
        var disappearing = new RadioButtons { Header = Strings.Get("RoomDisappearing"), MaxColumns = 2 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(disappearing, "disappearing-choice");
        foreach (var secs in RoomRules.DisappearingChoices) disappearing.Items.Add(SystemTexts.Disappearing(secs));
        disappearing.SelectedIndex = Math.Max(0, Array.IndexOf(RoomRules.DisappearingChoices, _room.DisappearingSecs));
        disappearing.SelectionChanged += (_, _) => Apply(new SettingsEdit(null, RoomRules.DisappearingChoices[Math.Max(0, disappearing.SelectedIndex)], null));
        var history = new ToggleSwitch { Header = Strings.Get("RoomShareHistory"), IsOn = _room.ShareHistory };
        history.Toggled += (_, _) => Apply(new SettingsEdit(null, null, history.IsOn));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(history, "share-history");
        panel.Children.Add(writers);
        panel.Children.Add(disappearing);
        panel.Children.Add(history);
        panel.Children.Add(Button("InviteButtonLabel", async () =>
        {
            var root = _dialog.XamlRoot;
            _dialog.Hide();
            await InviteDialog.ShowAsync(_context, root, _room.RoomId);
        }));
        return panel;
    }

    private void Apply(SettingsEdit edit) => _context.Try(async () => _room = await Session.Client.SetRoomSettings(_room.RoomId, edit));

    private StackPanel SharedSection()
    {
        var panel = Section("RoomShared");
        panel.Children.Add(new SharedContent(_context, _room.RoomId, OpenAndClose).View());
        return panel;
    }
}
