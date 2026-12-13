using Buccanet.Sdk;

namespace Buccanet.Windows.Core;

/// <summary>The rooms and lists as the core orders them: pinned first, then the most recently active.</summary>
public sealed class RoomDirectory
{
    private List<RoomInfo> _rooms = new();
    private List<ChatList> _lists = new();
    private Dictionary<string, string> _people = new();

    public IReadOnlyList<RoomInfo> All => _rooms;

    public IReadOnlyList<ChatList> Lists => _lists;

    /// <summary>Archived rooms stay archived when a message arrives.</summary>
    public bool KeepArchived { get; set; }

    public event Action? Changed;

    public RoomInfo? Find(string? roomId) => roomId is null ? null : _rooms.Find(room => room.RoomId == roomId);

    public void Replace(IEnumerable<RoomInfo> rooms)
    {
        _rooms = rooms.ToList();
        _people = _rooms
            .SelectMany(room => room.Members)
            .Where(member => member is { Own: false, PersonId: not null })
            .GroupBy(member => member.PersonId!)
            .ToDictionary(group => group.Key, group => group.First().Name);
        Changed?.Invoke();
    }

    public void ReplaceLists(IEnumerable<ChatList> lists)
    {
        _lists = lists.ToList();
        Changed?.Invoke();
    }

    /// <summary>
    /// The name a person reads for a room: its title, or in a direct chat the other person's name, known from the
    /// contacts or from any room the device shares with that person, also before the person joins the chat.
    /// </summary>
    public string? DisplayName(RoomInfo room, IEnumerable<Contact> contacts)
    {
        if (!string.IsNullOrWhiteSpace(room.Title)) return room.Title;
        if (room.Peer is not { } peer) return null;
        return contacts.FirstOrDefault(contact => contact.PersonId == peer)?.Name ?? _people.GetValueOrDefault(peer);
    }
}
