using System.Collections.ObjectModel;
using Buccanet.Sdk;

namespace Buccanet.Windows.Core;

/// <summary>One Buccanet device for the app: owns the Rust client and mirrors its state for the UI thread.</summary>
public sealed class Session
{
    private readonly SecureStore _store;
    private readonly Action<Action> _onUi;
    private BuccanetClient? _client;

    public ObservableCollection<RoomInfo> Rooms { get; } = new();
    public Dictionary<string, List<ChatMessage>> Messages { get; } = new();
    public List<PendingJoin> Pending { get; } = new();
    public string Name { get; private set; } = "";
    public string DeviceId { get; private set; } = "";
    public bool Live { get; private set; }
    public event Action? Changed;
    public event Action<string>? Notice;

    public static string RelayUrl => Environment.GetEnvironmentVariable("BUCCANET_RELAY") ?? "http://127.0.0.1:8758";

    public Session(SecureStore store, Action<Action> onUi)
    {
        _store = store;
        _onUi = onUi;
    }

    public bool HasDevice => _store.Load() is not null;

    public async Task OpenAsync()
    {
        var stored = _store.Load() ?? throw new InvalidOperationException("No device yet.");
        await StartAsync(BuccanetClient.Restore(stored, new Host(this)));
    }

    public async Task CreateDeviceAsync(string name) =>
        await StartAsync(await BuccanetClient.Register(RelayUrl, name, DeviceKind.Human, new Host(this)));

    private async Task StartAsync(BuccanetClient client)
    {
        _client = client;
        Name = client.Name();
        DeviceId = client.DeviceId();
        await client.Sync();
        await RefreshRoomsAsync();
        foreach (var room in Rooms.ToList())
        {
            await RefreshMessagesAsync(room.RoomId);
            if (room.Admin) Pending.AddRange(await client.PendingRequests(room.RoomId));
        }
        _ = Task.Run(() => client.Run());
    }

    private BuccanetClient Client => _client ?? throw new InvalidOperationException("The device is not open.");

    public async Task RefreshRoomsAsync()
    {
        var rooms = (await Client.Rooms()).OrderByDescending(room => room.LastSeq).ToList();
        _onUi(() =>
        {
            Rooms.Clear();
            foreach (var room in rooms) Rooms.Add(room);
            Changed?.Invoke();
        });
    }

    public async Task RefreshMessagesAsync(string roomId)
    {
        var list = (await Client.Messages(roomId, 0)).ToList();
        _onUi(() =>
        {
            Messages[roomId] = list;
            Changed?.Invoke();
        });
    }

    public async Task SendAsync(string roomId, string text)
    {
        await Client.SendText(roomId, text);
        await RefreshMessagesAsync(roomId);
    }

    public async Task<RoomInfo> CreateRoomAsync(string title, bool approval)
    {
        var policy = BuccanetFfiMethods.DefaultRoomPolicy() with { Approval = approval };
        var room = await Client.CreateRoom(string.IsNullOrWhiteSpace(title) ? null : title, policy);
        await RefreshRoomsAsync();
        return room;
    }

    public Task<string> InviteAsync(string roomId) => Client.CreateInvite(roomId);

    public async Task JoinAsync(string link)
    {
        await Client.Join(link);
        Notice?.Invoke("Join requested. The room appears once an admin lets you in.");
    }

    public async Task DecideAsync(PendingJoin request, bool approve)
    {
        if (approve) await Client.Approve(request.RoomId, request.RequestId);
        else await Client.Reject(request.RoomId, request.RequestId);
        CloseJoin(request.RequestId);
        await RefreshRoomsAsync();
    }

    /// <summary>A join request no longer waits: an admin let it in or declined it, here or on another device.</summary>
    private void CloseJoin(string requestId) => _onUi(() =>
    {
        Pending.RemoveAll(pending => pending.RequestId == requestId);
        Changed?.Invoke();
    });

    private void Apply(ClientEvent clientEvent)
    {
        switch (clientEvent)
        {
            case ClientEvent.Message message:
                _ = RefreshMessagesAsync(message.MessageValue.RoomId);
                _ = RefreshRoomsAsync();
                break;
            case ClientEvent.JoinRequested requested:
                _onUi(() => { Pending.Add(requested.Request); Notice?.Invoke($"{requested.Request.Name} asks to join."); });
                break;
            case ClientEvent.JoinClosed closed:
                CloseJoin(closed.RequestId);
                break;
            case ClientEvent.JoinRejected:
                _onUi(() => Notice?.Invoke("Your request to join was declined."));
                break;
            case ClientEvent.JoinedRoom or ClientEvent.RoomUpdated or ClientEvent.LeftRoom:
                _ = RefreshRoomsAsync();
                break;
            case ClientEvent.HistoryImported imported:
                _ = RefreshMessagesAsync(imported.RoomId);
                _onUi(() => Notice?.Invoke($"{imported.SharedBy} shared {imported.Count} earlier messages."));
                break;
            case ClientEvent.Connection connection:
                _onUi(() => { Live = connection.Live; Changed?.Invoke(); });
                break;
        }
    }

    /// <summary>SDK callbacks arrive on Rust threads.</summary>
    private sealed class Host(Session session) : BuccanetHost
    {
        public void OnEvent(ClientEvent @event) => session.Apply(@event);
        public void SaveState(byte[] state) => session._store.Save(state);
    }
}
