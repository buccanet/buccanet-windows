using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

public enum FilterKind
{
    All,
    Unread,
    Groups,
    List,
}

/// <summary>A chip under the search field: all rooms, unread ones, groups, or a list the person made.</summary>
public sealed record RoomFilter(FilterKind Kind, string? ListId = null)
{
    public static readonly RoomFilter All = new(FilterKind.All);
    public static readonly RoomFilter Unread = new(FilterKind.Unread);
    public static readonly RoomFilter Groups = new(FilterKind.Groups);

    public static RoomFilter ForList(string id) => new(FilterKind.List, id);

    public bool Matches(RoomInfo room) => Kind switch
    {
        FilterKind.Unread => IsUnread(room),
        FilterKind.Groups => RoomListPreview.IsGroup(room),
        FilterKind.List => ListId is not null && room.Lists.Contains(ListId),
        _ => true,
    };

    public static bool IsUnread(RoomInfo room) => room.Unread > 0 || room.MarkedUnread;

    /// <summary>
    /// The rooms a list shows, in the core's order (pinned first, then the most recent): the main list leaves out
    /// archived rooms and the person's devices room, and the archive shows only archived rooms.
    /// </summary>
    public static List<RoomInfo> Visible(IEnumerable<RoomInfo> rooms, RoomFilter filter, bool archive) =>
        rooms.Where(room => !room.Devices && room.Archived == archive && filter.Matches(room)).ToList();

    public static int ArchivedCount(IEnumerable<RoomInfo> rooms) => rooms.Count(room => room.Archived && !room.Devices);
}
