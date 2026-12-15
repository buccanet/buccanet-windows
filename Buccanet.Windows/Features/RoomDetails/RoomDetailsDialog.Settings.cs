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

    /// <summary>
    /// The group's settings, which every member sees and admins change: who sends messages, how long messages last,
    /// whether new members receive the history, and whether an admin approves new members, which turned off lets in
    /// the people waiting. Others see them as they stand, with the note that only admins change them.
    /// </summary>
    private StackPanel GroupSettings()
    {
        var editable = _room.Admin;
        var panel = Section("RoomAdminSettings");
        if (!editable) panel.Children.Add(Note("RoomOnlyAdminsChange", "only-admins-change"));
        var writers = new RadioButtons { Header = Strings.Get("RoomWhoWrites"), Items = { Strings.Get("RoomEveryoneWrites"), Strings.Get("RoomAdminsWrite") }, SelectedIndex = _room.AdminsOnly ? 1 : 0, IsEnabled = editable };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(writers, "who-writes");
        writers.SelectionChanged += (_, _) => ApplyChange(writers.SelectedIndex == 1, _room.AdminsOnly, SettingsEdits.Writers);
        var disappearing = new RadioButtons { Header = Strings.Get("RoomDisappearing"), MaxColumns = 2, IsEnabled = editable };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(disappearing, "disappearing-choice");
        foreach (var secs in RoomRules.DisappearingChoices) disappearing.Items.Add(SystemTexts.Disappearing(secs));
        disappearing.SelectedIndex = Math.Max(0, Array.IndexOf(RoomRules.DisappearingChoices, _room.DisappearingSecs));
        disappearing.SelectionChanged += (_, _) => ApplyChange(RoomRules.DisappearingChoices[Math.Max(0, disappearing.SelectedIndex)], _room.DisappearingSecs, SettingsEdits.Disappearing);
        var history = new ToggleSwitch { Header = Strings.Get("RoomShareHistory"), IsOn = _room.ShareHistory, IsEnabled = editable };
        history.Toggled += (_, _) => ApplyChange(history.IsOn, _room.ShareHistory, SettingsEdits.History);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(history, "share-history");
        var approval = new ToggleSwitch { Header = Strings.Get("RoomApproveMembers"), IsOn = _room.Policy.Approval, IsEnabled = editable };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(approval, "approve-members");
        approval.Toggled += (_, _) => ApplyChange(approval.IsOn, _room.Policy.Approval, SettingsEdits.Approval);
        panel.Children.Add(writers);
        panel.Children.Add(disappearing);
        panel.Children.Add(history);
        panel.Children.Add(approval);
        panel.Children.Add(Note("RoomApprovalOff", "approval-note"));
        if (!editable) return panel;
        panel.Children.Add(Button("InviteButtonLabel", async () =>
        {
            var root = _dialog.XamlRoot;
            _dialog.Hide();
            await InviteDialog.ShowAsync(_context, root, _room.RoomId);
        }));
        return panel;
    }

    private static TextBlock Note(string key, string id)
    {
        var note = new TextBlock { Text = Strings.Get(key), Style = (Style)Application.Current.Resources["SecondaryTextStyle"], TextWrapping = TextWrapping.Wrap };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(note, id);
        return note;
    }

    /// <summary>
    /// Sends a setting only when the person changed it: a control reports its first value as it loads, and that is
    /// no change, and for a member who is not an admin it would be refused.
    /// </summary>
    private void ApplyChange<T>(T chosen, T current, Func<T, SettingsEdit> edit)
    {
        if (!EqualityComparer<T>.Default.Equals(chosen, current)) Apply(edit(chosen));
    }

    private void Apply(SettingsEdit edit) => _context.Try(async () => _room = await Session.Client.SetRoomSettings(_room.RoomId, edit));

    private StackPanel SharedSection()
    {
        var panel = Section("RoomShared");
        panel.Children.Add(new SharedContent(_context, _room.RoomId, OpenAndClose).View());
        return panel;
    }
}
