using Buccanet.Sdk;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>A room's place in the list: one per room for the list's life, so its row and selection survive updates.</summary>
public sealed class RoomItem(string id)
{
    public string Id { get; } = id;

    public RoomInfo Room { get; set; } = null!;
}
