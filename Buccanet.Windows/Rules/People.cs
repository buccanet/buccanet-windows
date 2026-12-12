using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

/// <summary>A person the person can pick: by person id, with the name to show.</summary>
public sealed record Person(string PersonId, string Name, DeviceKind Kind, bool Contact);

/// <summary>Who can be invited now: contacts with a mailbox, then people met in rooms, each person once, never blocked.</summary>
public static class People
{
    public static List<Person> Invitable(IEnumerable<Contact> contacts, IEnumerable<RoomInfo> rooms)
    {
        var chosen = contacts.Where(c => c.Invitable && !c.Blocked).Select(c => new Person(c.PersonId, c.Name, c.Kind, true)).ToList();
        var known = chosen.Select(p => p.PersonId).ToHashSet();
        var met = rooms
            .SelectMany(room => room.Members)
            .Where(m => m is { Own: false, Invitable: true, PersonId: not null } && known.Add(m.PersonId!))
            .Select(m => new Person(m.PersonId!, m.Name, m.Kind, false));
        return [.. chosen.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase), .. met.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public static bool Matches(Person person, string query) =>
        query.Trim().Length == 0 || person.Name.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase);
}
