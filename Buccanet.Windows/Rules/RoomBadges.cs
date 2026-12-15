using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

/// <summary>
/// The marks of a room's row, read from the room as the core projects it and from nothing the app counts itself: the
/// unread badge with its count, or a dot for a room marked unread, the @ of an unread mention and the quiet levels.
/// </summary>
/// <param name="Count">The count the badge shows; -1 for the dot of a room marked unread with nothing new.</param>
public sealed record RoomBadges(bool Unread, int Count, bool Mention, bool MentionsOnly, bool Muted)
{
    public static RoomBadges Of(RoomInfo room) => new(
        room.Unread > 0 || room.MarkedUnread,
        room.Unread > 0 ? (int)room.Unread : -1,
        room.UnreadMentions > 0,
        room.Notifications == NotificationLevel.Mentions,
        room.Notifications == NotificationLevel.Off);
}
