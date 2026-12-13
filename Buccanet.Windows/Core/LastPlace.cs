using System.Text.Json;

namespace Buccanet.Windows.Core;

/// <summary>
/// Where the person left the app: the open room, and the message at the top of the view when they were reading above
/// the newest one. Kept in the app's local state folder, so a restart opens the room where they were.
/// </summary>
public sealed record LastPlace(string RoomId, string? MessageId)
{
    private const string FileName = "last-place.json";

    public static LastPlace? Load(string directory)
    {
        var path = Path.Combine(directory, FileName);
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<LastPlace>(File.ReadAllText(path));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Records the place, or forgets it when no room is open.</summary>
    public static void Save(string directory, LastPlace? place)
    {
        var path = Path.Combine(directory, FileName);
        if (place is null)
        {
            File.Delete(path);
            return;
        }
        File.WriteAllText(path, JsonSerializer.Serialize(place));
    }
}
