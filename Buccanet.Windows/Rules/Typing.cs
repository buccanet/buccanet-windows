using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

/// <summary>Who is typing in a room now, by name, leaving out the person's own devices.</summary>
public static class Typing
{
    public static List<string> Names(IEnumerable<Activity> activity, RoomInfo room) =>
        activity
            .Where(a => a.Typing)
            .Select(a => room.Members.FirstOrDefault(m => m.DeviceId == a.DeviceId))
            .Where(member => member is { Own: false })
            .Select(member => RoomPreview.FirstName(member!.Name))
            .Distinct()
            .ToList();
}
