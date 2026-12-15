using System.Collections.ObjectModel;
using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>The rows of the open conversation, keyed by id so the virtualising list keeps each element.</summary>
public sealed partial class RowCollection : ObservableCollection<TimelineRow>, IKeyIndexMapping
{
    public string KeyFromIndex(int index) => this[index].Key;

    public int IndexFromKey(string key)
    {
        for (var i = 0; i < Count; i++)
        {
            if (this[i].Key == key) return i;
        }
        return -1;
    }
}

public enum TimelineChangeKind
{
    Reset,
    Older,
    Newer,
    Updated,
}

/// <param name="FromOthers">New messages of others at the end, which count on the jump button while the person reads above.</param>
/// <param name="OwnSent">The person just wrote a message, so the view follows it down.</param>
public sealed record TimelineChange(TimelineChangeKind Kind, int FromOthers = 0, bool OwnSent = false);

/// <summary>
/// The open room's messages: loads the newest page, older pages as the reader nears the top, the window around a
/// message for a jump, and applies every event to the message of its id.
/// </summary>
public sealed class TimelineController(Session session, Action<Action> whenIdle)
{
    private TimelineChange? _queued;
    public const uint PageSize = 50;
    private const uint JumpRadius = 30;
    private const int UnreadReach = 600;
    private readonly LoadedMessages _loaded = new();

    public RowCollection Rows { get; } = new();
    public RoomInfo? Room { get; private set; }
    public bool Loading { get; private set; }
    public bool MoreBefore => _loaded.MoreBefore;
    public bool GapAfter => _loaded.GapAfter;
    public IReadOnlyList<ChatMessage> Messages => _loaded.Ordered;

    /// <summary>Messages of others after this seq were unread when the room opened; the separator stays where it was.</summary>
    public ulong? UnreadAfter { get; private set; }

    public event Action<TimelineChange>? Changed;

    public ChatMessage? Find(string id) => _loaded.Find(id);

    /// <summary>
    /// Whether the room a load or a call started for is still the open one: the person may have opened another
    /// meanwhile, and what comes back for the room they left must not land in the one they opened.
    /// </summary>
    private bool StillOpen(RoomInfo room) => Room?.RoomId == room.RoomId;

    public async Task OpenAsync(RoomInfo room, string? targetId)
    {
        Room = room;
        UnreadAfter = room.Unread > 0 ? room.ReadSeq : null;
        Loading = true;
        try
        {
            if (targetId is null || !await LoadAroundAsync(targetId)) await LoadNewestAsync();
            var waiting = await session.Client.Outbox(room.RoomId);
            if (!StillOpen(room)) return;
            foreach (var message in waiting) _loaded.Upsert(message, force: true);
        }
        finally
        {
            if (StillOpen(room)) Loading = false;
        }
        Rebuild(new TimelineChange(TimelineChangeKind.Reset));
    }

    public void Close()
    {
        Room = null;
        Rows.Clear();
    }

    private async Task LoadNewestAsync()
    {
        var room = Room!;
        var newest = await session.Client.MessagesPage(room.RoomId, null, PageSize);
        if (!StillOpen(room)) return;
        _loaded.Reset(newest, gapAfter: false);
        while (UnreadAfter is { } read && _loaded.MoreBefore && _loaded.OldestSeq > read + 1 && _loaded.Count < UnreadReach)
        {
            var older = await session.Client.MessagesPage(room.RoomId, _loaded.OldestSeq, PageSize);
            if (!StillOpen(room)) return;
            _loaded.Prepend(older);
        }
    }

    private async Task<bool> LoadAroundAsync(string messageId)
    {
        var room = Room!;
        var window = await session.Client.MessageWindow(room.RoomId, messageId, JumpRadius);
        if (window is null || !StillOpen(room)) return false;
        var newest = window.Messages.Length == 0 ? 0 : window.Messages.Max(m => m.Seq);
        _loaded.Reset(window, gapAfter: newest < room.LastSeq);
        return true;
    }

    public async Task LoadOlderAsync()
    {
        if (Loading || Room is not { } room || !_loaded.MoreBefore) return;
        Loading = true;
        try
        {
            var older = await session.Client.MessagesPage(room.RoomId, _loaded.OldestSeq, PageSize);
            if (!StillOpen(room)) return;
            _loaded.Prepend(older);
        }
        finally
        {
            if (StillOpen(room)) Loading = false;
        }
        Rebuild(new TimelineChange(TimelineChangeKind.Older));
    }

    /// <summary>Fills the messages a jump left out below, as the reader comes down to them.</summary>
    public async Task LoadNewerAsync()
    {
        if (Loading || Room is not { } room || !_loaded.GapAfter) return;
        Loading = true;
        try
        {
            var newer = await session.Client.Messages(room.RoomId, _loaded.NewestSeq);
            if (!StillOpen(room)) return;
            _loaded.Append(newer);
        }
        finally
        {
            if (StillOpen(room)) Loading = false;
        }
        Rebuild(new TimelineChange(TimelineChangeKind.Newer));
    }

    /// <summary>Whether a message is among the loaded ones.</summary>
    public bool Holds(string messageId) => _loaded.Find(messageId) is not null;

    /// <summary>Makes sure a message is loaded, reloading the window around it when it is not; false when it is gone.</summary>
    public async Task<bool> EnsureLoadedAsync(string messageId)
    {
        if (_loaded.Find(messageId) is not null) return true;
        if (Room is null) return false;
        if (!await LoadAroundAsync(messageId)) return false;
        Rebuild(new TimelineChange(TimelineChangeKind.Reset));
        return true;
    }

    /// <summary>Back to the newest messages, reloading them when a jump left a gap.</summary>
    public async Task LatestAsync()
    {
        if (!_loaded.GapAfter || Room is null) return;
        await LoadNewestAsync();
        Rebuild(new TimelineChange(TimelineChangeKind.Reset));
    }

    /// <summary>Shows a message the person just queued, at the end at once.</summary>
    public void ShowOwn(ChatMessage message)
    {
        if (message.RoomId != Room?.RoomId) return;
        _loaded.Upsert(message, force: true);
        Rebuild(new TimelineChange(TimelineChangeKind.Newer, OwnSent: true));
    }

    /// <summary>Takes a message changed by the person's action, as a reaction or an edit, before the event confirms it.</summary>
    public void Replace(ChatMessage message)
    {
        if (message.RoomId != Room?.RoomId || !_loaded.Upsert(message)) return;
        Rebuild(new TimelineChange(TimelineChangeKind.Updated));
    }

    /// <summary>Takes a message out of the view at once, as when the person deletes it for themselves or discards it.</summary>
    public void Drop(string messageId)
    {
        if (_loaded.Remove([messageId])) Rebuild(new TimelineChange(TimelineChangeKind.Updated));
    }

    /// <summary>Brings back a message the person had deleted for themselves.</summary>
    public async Task RestoreAsync(string messageId)
    {
        if (Room is not { } room) return;
        var window = await session.Client.MessageWindow(room.RoomId, messageId, 0);
        if (!StillOpen(room) || window?.Messages.FirstOrDefault(m => m.Id == messageId) is not { } message) return;
        _loaded.Upsert(message, force: true);
        Rebuild(new TimelineChange(TimelineChangeKind.Updated));
    }

    public void RoomChanged(RoomInfo room)
    {
        if (room.RoomId != Room?.RoomId) return;
        var groupChanged = RoomListPreview.IsGroup(room) != RoomListPreview.IsGroup(Room);
        Room = room;
        if (groupChanged) Rebuild(new TimelineChange(TimelineChangeKind.Updated));
    }

    /// <summary>Records that the person read the room up to the newest message shown.</summary>
    public async Task MarkReadAsync()
    {
        if (Room is not { } room || _loaded.GapAfter) return;
        var newest = _loaded.NewestSeq;
        if (newest == 0 || (newest <= room.ReadSeq && !room.MarkedUnread)) return;
        var read = await session.Client.MarkRead(room.RoomId, newest);
        if (StillOpen(room)) Room = read;
        if (room.MarkedUnread) await session.Client.SetMarkedUnread(room.RoomId, false);
    }

    public void Apply(ClientEvent clientEvent)
    {
        var roomId = Room?.RoomId;
        if (roomId is null) return;
        switch (clientEvent)
        {
            case ClientEvent.Message { MessageValue: var message } when message.RoomId == roomId:
                Arrived(message);
                break;
            case ClientEvent.Outgoing { OutgoingMessage: var message } when message.RoomId == roomId:
                Updated(message);
                break;
            case ClientEvent.MessageUpdated { UpdatedMessage: var message } when message.RoomId == roomId:
                Updated(message);
                break;
            case ClientEvent.Delivery delivery when delivery.RoomId == roomId:
                Core.TraceLog.Write($"delivery: received up to {delivery.DeliveredSeq}, read up to {delivery.ReadSeq}");
                if (_loaded.ApplyDelivery(delivery.DeliveredSeq, delivery.ReadSeq)) Rebuild(new TimelineChange(TimelineChangeKind.Updated));
                break;
            case ClientEvent.MessagesRemoved removed when removed.RoomId == roomId:
                if (_loaded.Remove(removed.Ids)) Rebuild(new TimelineChange(TimelineChangeKind.Updated));
                break;
            case ClientEvent.Transfer transfer when transfer.RoomId == roomId:
                Transferred(transfer);
                break;
        }
    }

    private void Arrived(ChatMessage message)
    {
        var isNew = _loaded.Find(message.Id) is null;
        if (!_loaded.Upsert(message)) return;
        var fromOthers = isNew && !message.Own && message.System is null ? 1 : 0;
        Rebuild(new TimelineChange(isNew ? TimelineChangeKind.Newer : TimelineChangeKind.Updated, fromOthers));
    }

    private void Updated(ChatMessage message)
    {
        if (message.ReplyTo is not null || _loaded.Find(message.Id)?.ReplyTo is not null)
        {
            TraceLog.Write($"message updated: {message.Id} quote={message.ReplyTo?.Id ?? "none"} deleted={message.ReplyTo?.Deleted}");
        }
        if (_loaded.Upsert(message)) Rebuild(new TimelineChange(TimelineChangeKind.Updated));
    }

    private void Transferred(ClientEvent.Transfer transfer)
    {
        if (_loaded.Find(transfer.MessageId) is not { } message) return;
        var attachments = message.Attachments
            .Select(a => a.Id == transfer.AttachmentId ? a with { Done = transfer.Done, Total = transfer.Total } : a)
            .ToArray();
        _loaded.Upsert(message with { Attachments = attachments });
        Rebuild(new TimelineChange(TimelineChangeKind.Updated));
    }

    /// <summary>
    /// Lays the rows out again once the UI thread is idle, so a burst of messages, joins and reactions updates the
    /// list in one pass; the changes of the burst are merged for the scroll decisions.
    /// </summary>
    private void Rebuild(TimelineChange change)
    {
        var first = _queued is null;
        _queued = Merge(_queued, change);
        if (first) whenIdle(Flush);
    }

    private static TimelineChange Merge(TimelineChange? queued, TimelineChange change)
    {
        if (queued is null) return change;
        var kind = (TimelineChangeKind)Math.Min((int)queued.Kind, (int)change.Kind);
        return new TimelineChange(kind, queued.FromOthers + change.FromOthers, queued.OwnSent || change.OwnSent);
    }

    private void Flush()
    {
        var change = _queued;
        _queued = null;
        if (change is null || Room is not { } room) return;
        var rows = TimelineRows.Build(_loaded.Ordered, UnreadAfter, RoomListPreview.IsGroup(room));
        KeyedSync.Apply(Rows, rows, row => row.Key);
        Changed?.Invoke(change);
    }
}
