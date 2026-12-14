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

    /// <param name="relay">The relay this device talks to; the walks' relay when null.</param>
    public static async Task<SecondDevice> CreateAsync(string name, string? relay = null)
    {
        var folder = Path.Combine(Path.GetTempPath(), "buccanet-second-" + Guid.NewGuid());
        // The core calls back on several threads at once, and the session keeps its state on the one thread it hands
        // work to, as the app's UI thread: here that work runs one piece at a time.
        var gate = new object();
        var session = new Session(new SecureStore(folder), action =>
        {
            lock (gate) action();
        }, relay ?? Relay);
        var device = new SecondDevice(session);
        OpenTrace();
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

    /// <summary>Lets in every device waiting to join a room this device administers, once one asks.</summary>
    public async Task ApproveAllAsync(string roomId)
    {
        for (var attempt = 0; attempt < 40; attempt++)
        {
            var waiting = await Client.PendingRequests(roomId);
            foreach (var request in waiting) await Client.Approve(roomId, request.RequestId);
            if (waiting.Length > 0) return;
            await Task.Delay(500);
        }
        throw new TimeoutException("Nobody asked to join.");
    }

    /// <summary>Answers the newest event of a room.</summary>
    public async Task AnswerEventAsync(string roomId, RsvpAnswer answer)
    {
        for (var attempt = 0; attempt < 40; attempt++)
        {
            var page = await Client.MessagesPage(roomId, null, 50);
            if (page.Messages.LastOrDefault(m => m.Event is not null) is { } gathering)
            {
                await Client.Rsvp(roomId, gathering.Id, answer);
                return;
            }
            await Task.Delay(500);
        }
        throw new TimeoutException("No event reached Grace.");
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

    /// <summary>
    /// The id of the newest message with this text among the room's last fifty, once it reached this device: a member
    /// just let in receives the room's earlier messages a moment after joining.
    /// </summary>
    public async Task<string> MessageIdAsync(string roomId, string text)
    {
        for (var attempt = 0; attempt < 60; attempt++)
        {
            var page = await Client.MessagesPage(roomId, null, 50);
            if (page.Messages.LastOrDefault(m => m.Text == text) is { } message) return message.Id;
            await Task.Delay(500);
        }
        throw new TimeoutException($"\"{text}\" never reached this device.");
    }

    /// <summary>The id of the newest poll with this question, once it reached this device.</summary>
    public async Task<string> PollIdAsync(string roomId, string question)
    {
        for (var attempt = 0; attempt < 60; attempt++)
        {
            var page = await Client.MessagesPage(roomId, null, 50);
            if (page.Messages.LastOrDefault(m => m.Poll?.Question == question) is { } poll) return poll.Id;
            await Task.Delay(500);
        }
        throw new TimeoutException($"The poll {question} never reached this device.");
    }

    /// <summary>Waits until Grace's device knows she is an admin of the room, as a promotion reaches it.</summary>
    public async Task AdminOfAsync(string roomId)
    {
        for (var attempt = 0; attempt < 60; attempt++)
        {
            if ((await Client.Rooms()).Any(room => room.RoomId == roomId && room.Admin)) return;
            await Task.Delay(500);
        }
        throw new TimeoutException("Grace never became an admin on her device.");
    }

    /// <summary>The photo of a member as this device knows it in a room: its bytes, or null while it has none.</summary>
    public async Task<byte[]?> PhotoOfAsync(string roomId, string name)
    {
        var room = (await Client.Rooms()).FirstOrDefault(r => r.RoomId == roomId);
        var member = room?.Members.FirstOrDefault(m => m.Name == name);
        return member?.Photo is { } id ? await Client.Photo(id) : null;
    }

    /// <summary>Waits until this device holds a member's photo in a room.</summary>
    public async Task<bool> SeesPhotoAsync(string roomId, string name)
    {
        for (var attempt = 0; attempt < 60; attempt++)
        {
            if (await PhotoOfAsync(roomId, name) is { Length: > 0 }) return true;
            await Task.Delay(500);
        }
        return false;
    }

    /// <summary>The device id of a member of a room, as this device knows it.</summary>
    public async Task<string> DeviceIdAsync(string roomId, string name)
    {
        for (var attempt = 0; attempt < 40; attempt++)
        {
            var room = (await Client.Rooms()).FirstOrDefault(r => r.RoomId == roomId);
            if (room?.Members.FirstOrDefault(m => m.Name == name) is { } member) return member.DeviceId;
            await Task.Delay(500);
        }
        throw new TimeoutException($"{name} is not a member on this device.");
    }

    /// <summary>The person id of a member of a room, as this device knows its card.</summary>
    public async Task<string> PersonIdAsync(string roomId, string name)
    {
        for (var attempt = 0; attempt < 40; attempt++)
        {
            var room = (await Client.Rooms()).FirstOrDefault(r => r.RoomId == roomId);
            if (room?.Members.FirstOrDefault(m => m.Name == name)?.PersonId is { } person) return person;
            await Task.Delay(500);
        }
        throw new TimeoutException($"{name} has no person card on this device.");
    }

    /// <summary>How many pictures of a room this device holds among the last fifty messages.</summary>
    public async Task<int> PictureCountAsync(string roomId) =>
        (await Client.MessagesPage(roomId, null, 50)).Messages.SelectMany(m => m.Attachments).Count(a => a.Kind == Buccanet.Sdk.AttachmentKind.Image && a.Width is not null);

    /// <summary>The size of the newest picture of a room as it arrived here, once as many as asked have.</summary>
    public async Task<(uint Width, uint Height)> PictureAsync(string roomId, int pictures)
    {
        for (var attempt = 0; attempt < 120; attempt++)
        {
            var page = await Client.MessagesPage(roomId, null, 50);
            var images = page.Messages.SelectMany(m => m.Attachments).Where(a => a.Kind == Buccanet.Sdk.AttachmentKind.Image && a.Width is not null).ToList();
            if (images.Count >= pictures) return (images[^1].Width!.Value, images[^1].Height!.Value);
            await Task.Delay(500);
        }
        throw new TimeoutException($"{pictures} pictures never reached this device.");
    }

    /// <summary>
    /// Waits for a text in any room of this device, accepting the invitations that wait, as a direct chat the person
    /// opened with Grace.
    /// </summary>
    public async Task<ChatMessage> ReceivedAsync(string text)
    {
        for (var attempt = 0; attempt < 120; attempt++)
        {
            foreach (var invitation in await Client.Invitations()) await Client.AcceptInvitation(invitation.LetterId);
            foreach (var room in await Client.Rooms())
            {
                var page = await Client.MessagesPage(room.RoomId, null, 50);
                if (page.Messages.FirstOrDefault(m => m.Text == text) is { } message) return message;
            }
            await Task.Delay(500);
        }
        throw new TimeoutException($"\"{text}\" never reached this device.");
    }

    /// <summary>The direct chat with a person, once its invitation reached this device and was accepted.</summary>
    public async Task<string> DirectWithAsync(string name)
    {
        for (var attempt = 0; attempt < 120; attempt++)
        {
            foreach (var invitation in await Client.Invitations()) await Client.AcceptInvitation(invitation.LetterId);
            var direct = (await Client.Rooms()).FirstOrDefault(room => room.Peer is not null && room.Members.Any(member => member.Name == name));
            if (direct is not null) return direct.RoomId;
            await Task.Delay(500);
        }
        throw new TimeoutException($"No direct chat with {name} reached this device.");
    }

    public async Task<string> JoinedAsync() => await _joined.Task.WaitAsync(TimeSpan.FromSeconds(60));

    /// <summary>Reads the room up to its newest message, which turns the person's ticks to read.</summary>
    /// <remarks>
    /// Grace's own message counts once the relay accepted it, so this waits for her outbox to empty: read before, the
    /// newest seq she knows can be one she had already read, and no receipt goes out.
    /// </remarks>
    public async Task ReadAllAsync(string roomId)
    {
        for (var attempt = 0; attempt < 40 && (await Client.Outbox(roomId)).Length > 0; attempt++) await Task.Delay(250);
        var page = await Client.MessagesPage(roomId, null, 50);
        var newest = page.Messages.LastOrDefault(m => m.Seq > 0);
        TraceLog.Write($"second device: reads up to {newest?.Seq.ToString() ?? "nothing"} of {page.Messages.Length} messages");
        if (newest is not null) await Client.MarkRead(roomId, newest.Seq);
    }

    /// <summary>The second devices' sessions trace, as the app's, beside the screenshots, apart from the app's trace.</summary>
    private static void OpenTrace()
    {
        var screens = Environment.GetEnvironmentVariable("SCREENSHOTS") ?? Path.Combine(Path.GetTempPath(), "buccanet-screens");
        var folder = Directory.CreateDirectory(Path.Combine(screens, "second-devices")).FullName;
        TraceLog.Open(folder);
    }
}
