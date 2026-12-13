using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Localization;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>A room's name as every screen shows it: its title, the other person in a direct chat, else Untitled room.</summary>
public static class RoomNames
{
    public static string Of(Session session, RoomInfo room) => session.RoomName(room) ?? Strings.Get("UntitledRoom");
}
