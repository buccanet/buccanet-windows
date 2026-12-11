using Buccanet.Sdk;
using Buccanet.Windows.Features.Actions;
using Buccanet.Windows.Features.Conversation;
using Buccanet.Windows.Features.Lock;
using Buccanet.Windows.Features.Media;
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
        foreach (var level in NotificationLevels.All) levels.Items.Add(NotificationLevels.Label(level));
        levels.SelectedIndex = Array.IndexOf(NotificationLevels.All, _room.Notifications);
        levels.SelectionChanged += (_, _) =>
        {
            if (levels.SelectedIndex >= 0) _context.Try(() => Session.Client.SetRoomNotifications(_room.RoomId, NotificationLevels.All[levels.SelectedIndex]));
        };
        var locked = new ToggleSwitch { Header = Strings.Get("RoomLocked"), IsOn = _room.Locked };
        locked.Toggled += async (_, _) =>
        {
            if (locked.IsOn == _room.Locked) return;
            if (await ChatLock.VerifyAsync(_context, locked.IsOn ? "LockReasonLock" : "LockReasonUnlock")) _context.Try(() => Session.Client.SetRoomLocked(_room.RoomId, locked.IsOn));
            else locked.IsOn = _room.Locked;
        };
        panel.Children.Add(levels);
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
            if (await StarredDialog.ShowAsync(_context, root, _room.RoomId) is { } message) _result = new RoomDetailsResult(message.RoomId, message.Id);
        }));
        return panel;
    }

    /// <summary>For admins: who writes, how long messages last, and whether new members receive the history.</summary>
    private StackPanel AdminSettings()
    {
        var panel = Section("RoomAdminSettings");
        var writers = new RadioButtons { Header = Strings.Get("RoomWhoWrites"), Items = { Strings.Get("RoomEveryoneWrites"), Strings.Get("RoomAdminsWrite") }, SelectedIndex = _room.AdminsOnly ? 1 : 0 };
        writers.SelectionChanged += (_, _) => Apply(new SettingsEdit(writers.SelectedIndex == 1, null, null));
        var disappearing = new RadioButtons { Header = Strings.Get("RoomDisappearing"), MaxColumns = 2 };
        foreach (var secs in RoomRules.DisappearingChoices) disappearing.Items.Add(SystemTexts.Disappearing(secs));
        disappearing.SelectedIndex = Math.Max(0, Array.IndexOf(RoomRules.DisappearingChoices, _room.DisappearingSecs));
        disappearing.SelectionChanged += (_, _) => Apply(new SettingsEdit(null, RoomRules.DisappearingChoices[Math.Max(0, disappearing.SelectedIndex)], null));
        var history = new ToggleSwitch { Header = Strings.Get("RoomShareHistory"), IsOn = _room.ShareHistory };
        history.Toggled += (_, _) => Apply(new SettingsEdit(null, null, history.IsOn));
        panel.Children.Add(writers);
        panel.Children.Add(disappearing);
        panel.Children.Add(history);
        panel.Children.Add(Button("InviteButtonLabel", async () => await InviteDialog.ShowAsync(_context, _dialog.XamlRoot, _room.RoomId)));
        return panel;
    }

    private void Apply(SettingsEdit edit) => _context.Try(async () => _room = await Session.Client.SetRoomSettings(_room.RoomId, edit));

    private StackPanel SharedSection()
    {
        var panel = Section("RoomShared");
        var load = new Button { Content = Strings.Get("RoomSharedShow") };
        load.Click += async (_, _) =>
        {
            load.IsEnabled = false;
            var shared = await Shared.CollectAsync(Session, _room.RoomId);
            panel.Children.Remove(load);
            ShowShared(panel, shared);
        };
        panel.Children.Add(load);
        return panel;
    }

    private void ShowShared(StackPanel panel, Shared shared)
    {
        panel.Children.Add(new TextBlock { Text = Strings.Format("RoomSharedCounts", shared.Media.Count, shared.Links.Count, shared.Files.Count), Style = (Style)Application.Current.Resources["SecondaryTextStyle"] });
        var grid = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 84, ItemHeight = 84 };
        var viewed = shared.Media.Select(item => new ViewedMedia(item.Message, item.Attachment)).ToList();
        for (var i = 0; i < Math.Min(24, viewed.Count); i++)
        {
            var index = i;
            var tile = new MediaTile(80, 80);
            tile.Show(viewed[i].Attachment, Session, null);
            tile.Click += (_, _) => MediaViewer.Open(_context, _dialog.XamlRoot, viewed, index);
            grid.Children.Add(tile);
        }
        panel.Children.Add(grid);
        foreach (var (_, link) in shared.Links.Take(20))
        {
            if (Uri.TryCreate(link, UriKind.Absolute, out var uri)) panel.Children.Add(new HyperlinkButton { Content = link, NavigateUri = uri });
        }
        foreach (var (_, file) in shared.Files.Take(20)) panel.Children.Add(new FileCard(file, _context));
    }
}
