using Buccanet.Sdk;

namespace Buccanet.Windows.Core;

/// <summary>The rooms and lists as the core orders them: pinned first, then the most recently active.</summary>
public sealed class RoomDirectory
{
    private List<RoomInfo> _rooms = new();
    private List<ChatList> _lists = new();

    public IReadOnlyList<RoomInfo> All => _rooms;

    public IReadOnlyList<ChatList> Lists => _lists;

    /// <summary>Archived rooms stay archived when a message arrives.</summary>
    public bool KeepArchived { get; set; }

    public event Action? Changed;

    public RoomInfo? Find(string? roomId) => roomId is null ? null : _rooms.Find(room => room.RoomId == roomId);

    public void Replace(IEnumerable<RoomInfo> rooms)
    {
        _rooms = rooms.ToList();
        Changed?.Invoke();
    }

    public void ReplaceLists(IEnumerable<ChatList> lists)
    {
        _lists = lists.ToList();
        Changed?.Invoke();
    }

    /// <summary>
    /// The name a person reads for a room: its title, or in a direct chat the other person's name, which the core
    /// takes from the person's card, also before they join.
    /// </summary>
    public static string? DisplayName(RoomInfo room) => string.IsNullOrWhiteSpace(room.Title) ? room.PeerName : room.Title;
}
