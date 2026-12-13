using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Buccanet.Windows.Core;

/// <summary>A voice message recorded and not sent yet: its sound, length and waveform.</summary>
public sealed record VoiceDraft(string RoomId, byte[] Audio, string Mime, ulong DurationMs, byte[] Waveform);

/// <summary>
/// The voice drafts of each room, kept on disk in the app's local state folder until they are sent or deleted, so a
/// recording survives leaving the room and closing the app.
/// </summary>
public sealed class VoiceDrafts
{
    private sealed record Meta(string RoomId, string Mime, ulong DurationMs, byte[] Waveform);

    private readonly string _folder;
    private readonly Dictionary<string, Meta> _known = new();

    public VoiceDrafts(string directory)
    {
        _folder = Path.Combine(directory, "voice-drafts");
        Directory.CreateDirectory(_folder);
        foreach (var file in Directory.GetFiles(_folder, "*.json"))
        {
            if (Read(file) is { } meta) _known[meta.RoomId] = meta;
        }
    }

    public event Action? Changed;

    /// <summary>The length of a room's voice draft, or null when it has none.</summary>
    public ulong? Length(string roomId) => _known.TryGetValue(roomId, out var meta) ? meta.DurationMs : null;

    public void Save(VoiceDraft draft)
    {
        var name = Name(draft.RoomId);
        File.WriteAllBytes(Path.Combine(_folder, name + ".audio"), draft.Audio);
        var meta = new Meta(draft.RoomId, draft.Mime, draft.DurationMs, draft.Waveform);
        File.WriteAllText(Path.Combine(_folder, name + ".json"), JsonSerializer.Serialize(meta));
        _known[draft.RoomId] = meta;
        Changed?.Invoke();
    }

    public VoiceDraft? Load(string roomId)
    {
        if (!_known.TryGetValue(roomId, out var meta)) return null;
        var audio = Path.Combine(_folder, Name(roomId) + ".audio");
        return File.Exists(audio) ? new VoiceDraft(roomId, File.ReadAllBytes(audio), meta.Mime, meta.DurationMs, meta.Waveform) : null;
    }

    public void Delete(string roomId)
    {
        if (!_known.Remove(roomId)) return;
        File.Delete(Path.Combine(_folder, Name(roomId) + ".audio"));
        File.Delete(Path.Combine(_folder, Name(roomId) + ".json"));
        Changed?.Invoke();
    }

    private static Meta? Read(string file)
    {
        try
        {
            return JsonSerializer.Deserialize<Meta>(File.ReadAllText(file));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>A file name for a room id, which may hold characters a file name cannot.</summary>
    private static string Name(string roomId) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(roomId)))[..32];
}
