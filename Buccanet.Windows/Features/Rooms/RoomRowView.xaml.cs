using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>A room in the list: photo, title, contextual time, preview or draft, and its marks and unread count.</summary>
public sealed partial class RoomRowView : UserControl
{
    private string? _roomId;

    public RoomRowView() => InitializeComponent();

    protected override Microsoft.UI.Xaml.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new Design.NamedAutomationPeer(this, Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Group);

    public void Show(RoomInfo room, Session session, DateTime now)
    {
        var changedRoom = _roomId != room.RoomId;
        _roomId = room.RoomId;
        var title = RoomNames.Of(room);
        TitleText.Text = title;
        Avatar.DisplayName = title;
        TimeText.Text = room.LastActivityMs == 0 ? "" : TimeLabels.RoomTime(TimeLabels.FromUnixMs(room.LastActivityMs), now, Strings.Culture, Strings.Get("Yesterday"));
        ShowPreview(RoomListPreview.For(room, session.VoiceDrafts.Length(room.RoomId)), room, session.DeviceId);
        ShowMarks(room);
        Describe(title, room);
        if (changedRoom) Avatar.ProfilePicture = null;
        _ = LoadPhotoAsync(room, session);
    }

    private void ShowPreview(Preview preview, RoomInfo room, string ownDeviceId)
    {
        DraftLabel.Visibility = preview.Kind is PreviewKind.Draft or PreviewKind.VoiceDraft ? Visibility.Visible : Visibility.Collapsed;
        var glyph = PreviewTexts.Glyph(preview.Kind);
        PreviewIcon.Glyph = glyph ?? "";
        PreviewIcon.Visibility = glyph is null ? Visibility.Collapsed : Visibility.Visible;
        PreviewText.Text = PreviewTexts.Line(preview, room.LastMessage, ownDeviceId);
    }

    private void ShowMarks(RoomInfo room)
    {
        PinIcon.Visibility = room.PinnedAtMs is null ? Visibility.Collapsed : Visibility.Visible;
        MutedIcon.Visibility = room.Notifications == NotificationLevel.Off ? Visibility.Visible : Visibility.Collapsed;
        MentionsOnlyIcon.Visibility = room.Notifications == NotificationLevel.Mentions ? Visibility.Visible : Visibility.Collapsed;
        LockIcon.Visibility = room.Locked ? Visibility.Visible : Visibility.Collapsed;
        MentionMark.Visibility = room.UnreadMentions > 0 ? Visibility.Visible : Visibility.Collapsed;
        var unread = room.Unread > 0 || room.MarkedUnread;
        UnreadBadge.Visibility = unread ? Visibility.Visible : Visibility.Collapsed;
        UnreadBadge.Value = room.Unread > 0 ? (int)room.Unread : -1;
        Optics.Badge(UnreadBadge);
    }

    private void Describe(string title, RoomInfo room)
    {
        var name = room.Unread > 0 ? Strings.Plural("RoomRowUnread", room.Unread, title, room.Unread) : title;
        var marks = new[]
        {
            room.MarkedUnread ? Strings.Get("SpokenMarkedUnread") : "",
            room.PinnedAtMs is not null ? Strings.Get("SpokenPinned") : "",
            room.Notifications == NotificationLevel.Off ? Strings.Get("SpokenMuted") : "",
            room.Notifications == NotificationLevel.Mentions ? Strings.Get("SpokenMentionsOnly") : "",
            room.Locked ? Strings.Get("SpokenLocked") : "",
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, string.Join(", ", marks.Prepend(name).Where(part => part.Length > 0)));
    }

    private async Task LoadPhotoAsync(RoomInfo room, Session session)
    {
        var picture = await Pictures.Room(session, room);
        if (_roomId == room.RoomId) Avatar.ProfilePicture = picture;
    }
}
