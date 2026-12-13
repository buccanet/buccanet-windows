using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

public enum StatusKind
{
    Members,
    Online,
    Typing,
    Recording,
}

/// <summary>What the header's status line says: who records, else who types, else online for a direct chat.</summary>
public sealed record RoomStatus(StatusKind Kind, IReadOnlyList<string> Names);

/// <summary>
/// The status of a room from its members' activity, leaving out the person's own devices. Online comes only from
/// the presence a member shares, as the core reports it, for the other person of a direct chat.
/// </summary>
public static class Typing
{
    public static List<string> Names(IEnumerable<Activity> activity, RoomInfo room) => Who(activity, room, a => a.Typing);

    public static RoomStatus Status(IReadOnlyList<Activity> activity, RoomInfo room)
    {
        var recording = Who(activity, room, a => a.Recording);
        if (recording.Count > 0) return new RoomStatus(StatusKind.Recording, recording);
        var typing = Who(activity, room, a => a.Typing && !a.Recording);
        if (typing.Count > 0) return new RoomStatus(StatusKind.Typing, typing);
        var direct = room.Peer is not null;
        var online = Who(activity, room, a => a.Presence is Presence.Online or Presence.Working);
        return direct && online.Count > 0 ? new RoomStatus(StatusKind.Online, online) : new RoomStatus(StatusKind.Members, []);
    }

    private static List<string> Who(IEnumerable<Activity> activity, RoomInfo room, Func<Activity, bool> doing) =>
        activity
            .Where(doing)
            .Select(a => room.Members.FirstOrDefault(m => m.DeviceId == a.DeviceId))
            .Where(member => member is { Own: false })
            .Select(member => RoomListPreview.FirstName(member!.Name))
            .Distinct()
            .ToList();
}
