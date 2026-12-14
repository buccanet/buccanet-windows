using Buccanet.Sdk;

namespace Buccanet.Windows.Core;

public enum ConnectionState
{
    Connecting,
    Live,
    Offline,
}

/// <summary>A sentence for the person, named by its key in the string catalogue, with the values it takes.</summary>
public sealed record Notice(string Key, string[] Args)
{
    public static Notice Of(string key, params string[] args) => new(key, args);
}

/// <summary>
/// One Buccanet device for the app: owns the Rust client, opens on the saved state without waiting for the relay,
/// follows the relay in the background and hands every event to the UI thread.
/// </summary>
public sealed partial class Session
{
    private readonly SecureStore _store;
    private readonly string _relay;
    private readonly Action<Action> _onUi;
    private BuccanetClient? _client;
    private bool _pendingLoaded;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly object _refreshLock = new();
    private bool _refreshQueued;

    public RoomDirectory Rooms { get; } = new();
    public JoinRequests Pending { get; } = new();

    /// <summary>The person's contacts, kept in step with ContactsUpdated.</summary>
    public IReadOnlyList<Contact> Contacts { get; private set; } = [];
    public string Name { get; private set; } = "";
    public string DeviceId { get; private set; } = "";
    public ConnectionState Connection { get; private set; } = ConnectionState.Connecting;

    /// <summary>Every event of the core, on the UI thread, after the session took what it keeps.</summary>
    public event Action<ClientEvent>? Received;
    public event Action? ConnectionChanged;
    public event Action? PendingChanged;
    public event Action<Notice>? Notice;

    /// <summary>The person is out of a room with texts never sent there, the draft included, to offer back.</summary>
    public event Action<UnsentTexts>? Unsent;

    public static string RelayUrl => Environment.GetEnvironmentVariable("BUCCANET_RELAY") ?? "http://127.0.0.1:8758";

    /// <param name="relay">The relay a new device registers with; the app's own, from the environment, when null.</param>
    public Session(SecureStore store, Action<Action> onUi, string? relay = null)
    {
        _store = store;
        _onUi = onUi;
        _relay = relay ?? RelayUrl;
        VoiceDrafts = new VoiceDrafts(store.Directory);
    }

    /// <summary>Voice messages recorded and not sent, kept per room on this device.</summary>
    public VoiceDrafts VoiceDrafts { get; }

    public bool HasDevice => _store.Load() is not null;

    /// <summary>The app's local state folder, for the settings this device keeps to itself.</summary>
    public string LocalDirectory => _store.Directory;

    public BuccanetClient Client => _client ?? throw new InvalidOperationException("The device is not open.");

    /// <summary>Reopens the device from its sealed state and shows what it holds at once.</summary>
    public async Task OpenAsync()
    {
        var stored = _store.Load() ?? throw new InvalidOperationException("No device yet.");
        await StartAsync(BuccanetClient.Restore(stored, new Host(this)));
    }

    public async Task CreateDeviceAsync(string name) =>
        await StartAsync(await BuccanetClient.Register(_relay, name, DeviceKind.Human, new Host(this)));

    private async Task StartAsync(BuccanetClient client)
    {
        _client = client;
        Name = client.Name();
        DeviceId = client.DeviceId();
        client.SetMediaDir(_store.MediaDirectory);
        await RefreshRoomsAsync();
        var contacts = await client.Contacts();
        var lists = await client.Lists();
        var keep = await client.KeepArchived();
        _onUi(() =>
        {
            Contacts = contacts;
            Rooms.KeepArchived = keep;
            Rooms.ReplaceLists(lists);
        });
        await LoadInvitationsAsync();
        await ReloadWaitingAsync();
        _ = Task.Run(() => client.Run());
    }

    /// <summary>Reads the rooms and completes once the UI thread holds them, so a caller can open what it just made.</summary>
    public async Task RefreshRoomsAsync()
    {
        var rooms = await Client.Rooms();
        var applied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _onUi(() =>
        {
            Rooms.Replace(rooms);
            applied.SetResult();
        });
        await applied.Task;
    }

    /// <summary>
    /// Reads the rooms again after a burst of events at most twice: one read runs, and events that arrive meanwhile
    /// share a single read after it.
    /// </summary>
    private async void QueueRoomsRefresh()
    {
        lock (_refreshLock)
        {
            if (_refreshQueued) return;
            _refreshQueued = true;
        }
        await _refreshGate.WaitAsync();
        try
        {
            lock (_refreshLock) _refreshQueued = false;
            await RefreshRoomsAsync();
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    public async Task<RoomInfo> CreateRoomAsync(string title, bool approval)
    {
        var policy = BuccanetFfiMethods.DefaultRoomPolicy() with { Approval = approval };
        var room = await Client.CreateRoom(string.IsNullOrWhiteSpace(title) ? null : title, policy);
        await RefreshRoomsAsync();
        return room;
    }

    /// <summary>Asks to join from a link the person looked at; an open group lets them in without an admin.</summary>
    public async Task JoinAsync(string link, bool approval)
    {
        await Client.Join(link);
        await ReloadWaitingAsync();
        _onUi(() => Notice?.Invoke(Core.Notice.Of(approval ? "NoticeJoinRequested" : "NoticeJoining")));
    }

    public async Task DecideAsync(PendingJoin request, bool approve)
    {
        if (approve) await Client.Approve(request.RoomId, request.RequestId);
        else await Client.Reject(request.RoomId, request.RequestId);
        CloseJoin(request.RequestId);
        await RefreshRoomsAsync();
    }

    /// <summary>The join requests of the rooms this device administers, read once the relay answers.</summary>
    private async Task LoadPendingAsync()
    {
        var waiting = new List<PendingJoin>();
        foreach (var room in Rooms.All.Where(room => room.Admin).ToList())
        {
            try { waiting.AddRange(await Client.PendingRequests(room.RoomId)); }
            catch (BuccanetException) { return; }
        }
        _onUi(() =>
        {
            _pendingLoaded = true;
            Pending.Replace(waiting);
            PendingChanged?.Invoke();
        });
    }

    /// <summary>A join request no longer waits: an admin let it in or declined it, here or on another device.</summary>
    private void CloseJoin(string requestId) => _onUi(() =>
    {
        Pending.Close(requestId);
        PendingChanged?.Invoke();
    });

    private void Apply(ClientEvent clientEvent)
    {
        switch (clientEvent)
        {
            case ClientEvent.LeftRoom left:
                QueueRoomsRefresh();
                _onUi(() =>
                {
                    Pending.ForgetRoom(left.RoomId);
                    PendingChanged?.Invoke();
                });
                if (left.Unsent.Length > 0) _onUi(() => Unsent?.Invoke(new UnsentTexts(left.Title, left.Unsent)));
                break;
            case ClientEvent.JoinedRoom:
                QueueRoomsRefresh();
                _ = ReloadWaitingAsync();
                break;
            case ClientEvent.Message or ClientEvent.Outgoing or ClientEvent.MessageUpdated or ClientEvent.MessagesRemoved
                or ClientEvent.RoomUpdated:
                QueueRoomsRefresh();
                break;
            case ClientEvent.Invited invited:
                Invited(invited.Invitation);
                break;
            case ClientEvent.ContactsUpdated updated:
                _onUi(() => Contacts = updated.Contacts);
                break;
            case ClientEvent.ListsUpdated lists:
                _onUi(() => Rooms.ReplaceLists(lists.Lists));
                break;
            case ClientEvent.JoinRequested requested:
                _onUi(() =>
                {
                    Pending.Add(requested.Request);
                    PendingChanged?.Invoke();
                });
                break;
            case ClientEvent.JoinClosed closed:
                CloseJoin(closed.RequestId);
                break;
            case ClientEvent.JoinRejected:
                // The person asked to join and waits: this ends the wait, with what they can do next.
                _ = ReloadWaitingAsync();
                _onUi(() => Notice?.Invoke(Core.Notice.Of("NoticeJoinRejected")));
                break;
            case ClientEvent.Connection connection:
                OnConnection(connection.Live);
                break;
        }
        _onUi(() => Received?.Invoke(clientEvent));
    }

    private void OnConnection(bool live)
    {
        if (live && !_pendingLoaded) _ = LoadPendingAsync();
        _onUi(() =>
        {
            Connection = live ? ConnectionState.Live : ConnectionState.Offline;
            ConnectionChanged?.Invoke();
        });
    }

    /// <summary>SDK callbacks arrive on Rust threads.</summary>
    /// <summary>
    /// The callbacks the core makes on its own threads. An exception thrown here would cross into Rust and abort the
    /// process, so each one stops at this boundary and goes to the error log with its stack.
    /// </summary>
    private sealed class Host(Session session) : BuccanetHost
    {
        public void OnEvent(ClientEvent @event) => Guarded(() => session.Apply(@event));

        public void SaveState(byte[] state) => Guarded(() => session._store.Save(state));

        private static void Guarded(Action callback)
        {
            try
            {
                callback();
            }
            catch (Exception error)
            {
                ErrorLog.Write(error);
            }
        }
    }
}
