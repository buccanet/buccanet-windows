using Buccanet.Sdk;
using Buccanet.Windows.Core;

namespace Buccanet.Windows.UiTests;

/// <summary>Another member in the room, run in the test through the app's own session code.</summary>
public sealed class SecondDevice
{
    public static string Relay => Environment.GetEnvironmentVariable("BUCCANET_RELAY") ?? "http://127.0.0.1:8758";

    private readonly Session _session;
    private readonly TaskCompletionSource<string> _joined = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private SecondDevice(Session session)
    {
        _session = session;
        session.Received += clientEvent =>
        {
            if (clientEvent is ClientEvent.JoinedRoom joined) _joined.TrySetResult(joined.Room.RoomId);
        };
    }

    public BuccanetClient Client => _session.Client;

    public static async Task<SecondDevice> CreateAsync(string name)
    {
        var folder = Path.Combine(Path.GetTempPath(), "buccanet-second-" + Guid.NewGuid());
        var session = new Session(new SecureStore(folder), action => action());
        var device = new SecondDevice(session);
        await session.CreateDeviceAsync(name);
        return device;
    }

    public async Task AskToJoinAsync(string link) => await Client.Join(link);

    /// <summary>Adds another device's person as a contact through its contact link; returns the person id.</summary>
    public async Task<string> AddContactAsync(SecondDevice other, string name)
    {
        var contacts = await Client.AddContactLink(await other.Client.ContactLink());
        return contacts.First(contact => contact.Name == name).PersonId;
    }

    /// <summary>Waits until a message with this text reaches the room, as one the person sent from a notification.</summary>
    public async Task<bool> SeesAsync(string roomId, string text)
    {
        for (var attempt = 0; attempt < 40; attempt++)
        {
            var page = await Client.MessagesPage(roomId, null, 50);
            if (page.Messages.Any(m => m.Text == text)) return true;
            await Task.Delay(500);
        }
        return false;
    }

    public async Task<string> JoinedAsync() => await _joined.Task.WaitAsync(TimeSpan.FromSeconds(60));

    /// <summary>Reads the room up to its newest message, which turns the person's ticks to read.</summary>
    public async Task ReadAllAsync(string roomId)
    {
        var page = await Client.MessagesPage(roomId, null, 50);
        if (page.Messages.LastOrDefault(m => m.Seq > 0) is { } newest) await Client.MarkRead(roomId, newest.Seq);
    }
}
