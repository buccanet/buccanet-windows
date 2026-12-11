using Buccanet.Sdk;

namespace Buccanet.Windows.Core;

/// <summary>
/// The messages of one room the app holds in memory: a window of the log in seq order, then the outbox in the
/// order written. Every change goes through here, keyed by message id, so a bubble is replaced in place.
/// </summary>
public sealed class LoadedMessages
{
    private readonly List<ChatMessage> _logged = new();
    private readonly List<ChatMessage> _outbox = new();

    /// <summary>Older messages remain before the window.</summary>
    public bool MoreBefore { get; private set; }

    /// <summary>A jump left newer messages out of the window; they load when the reader comes down.</summary>
    public bool GapAfter { get; private set; }

    public IReadOnlyList<ChatMessage> Ordered => [.. _logged, .. _outbox];

    public ulong OldestSeq => _logged.Count > 0 ? _logged[0].Seq : 0;

    public ulong NewestSeq => _logged.Count > 0 ? _logged[^1].Seq : 0;

    public int Count => _logged.Count + _outbox.Count;

    public ChatMessage? Find(string id) => _logged.Find(m => m.Id == id) ?? _outbox.Find(m => m.Id == id);

    /// <summary>Starts over from a page: the newest page, or the page around a message a jump aims at.</summary>
    public void Reset(MessagePage page, bool gapAfter)
    {
        _logged.Clear();
        _outbox.Clear();
        MoreBefore = page.MoreBefore;
        GapAfter = gapAfter;
        foreach (var message in page.Messages) Place(message);
    }

    /// <summary>Adds a page of older messages before the window.</summary>
    public void Prepend(MessagePage page)
    {
        MoreBefore = page.MoreBefore;
        foreach (var message in page.Messages)
        {
            if (Find(message.Id) is null) Place(message);
        }
    }

    /// <summary>Adds the messages after the window that a jump left out, which closes the gap.</summary>
    public void Append(IEnumerable<ChatMessage> newer)
    {
        foreach (var message in newer) Upsert(message, force: true);
        GapAfter = false;
    }

    /// <summary>
    /// Takes a new or changed message. A message outside the window is left out: older than the oldest loaded one
    /// while more remain before, or newer than a gap. Returns whether the window changed.
    /// </summary>
    public bool Upsert(ChatMessage message, bool force = false)
    {
        var known = Find(message.Id) is not null;
        if (!known && !force && !InWindow(message)) return false;
        var outboxIndex = _outbox.FindIndex(m => m.Id == message.Id);
        _logged.RemoveAll(m => m.Id == message.Id);
        if (message.Seq == 0 && outboxIndex >= 0)
        {
            _outbox[outboxIndex] = message;
            return true;
        }
        _outbox.RemoveAll(m => m.Id == message.Id);
        Place(message);
        return true;
    }

    public bool Remove(IEnumerable<string> ids)
    {
        var gone = new HashSet<string>(ids);
        return _logged.RemoveAll(m => gone.Contains(m.Id)) + _outbox.RemoveAll(m => gone.Contains(m.Id)) > 0;
    }

    /// <summary>Moves the ticks of the person's messages up to the seqs every other member received and read; never down.</summary>
    public bool ApplyDelivery(ulong deliveredSeq, ulong readSeq)
    {
        var changed = false;
        for (var i = 0; i < _logged.Count; i++)
        {
            var message = _logged[i];
            var raised = Raised(message, deliveredSeq, readSeq);
            if (raised == message.Delivery) continue;
            _logged[i] = message with { Delivery = raised };
            changed = true;
        }
        return changed;
    }

    private static Delivery? Raised(ChatMessage message, ulong deliveredSeq, ulong readSeq)
    {
        if (!message.Own || message.Seq == 0 || message.Delivery is not { } current) return message.Delivery;
        if (current is Delivery.Pending or Delivery.Failed) return current;
        var reached = message.Seq <= readSeq ? Delivery.Read : message.Seq <= deliveredSeq ? Delivery.Delivered : Delivery.Sent;
        return Rank(reached) > Rank(current) ? reached : current;
    }

    private static int Rank(Delivery delivery) => delivery switch
    {
        Delivery.Sent => 1,
        Delivery.Delivered => 2,
        Delivery.Read => 3,
        _ => 0,
    };

    private bool InWindow(ChatMessage message)
    {
        if (message.Seq == 0) return true;
        if (_logged.Count == 0) return !GapAfter;
        if (message.Seq < OldestSeq) return !MoreBefore;
        return message.Seq < NewestSeq || !GapAfter;
    }

    private void Place(ChatMessage message)
    {
        if (message.Seq == 0)
        {
            _outbox.Add(message);
            return;
        }
        var index = _logged.FindLastIndex(m => m.Seq < message.Seq) + 1;
        _logged.Insert(index, message);
    }
}
