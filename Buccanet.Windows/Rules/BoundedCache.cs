namespace Buccanet.Windows.Rules;

/// <summary>A memory cache that keeps the most recently used entries up to a total cost, dropping the oldest first.</summary>
public sealed class BoundedCache<TValue>(long budget)
{
    private readonly Dictionary<string, LinkedListNode<(string Key, TValue Value, long Cost)>> _entries = new();
    private readonly LinkedList<(string Key, TValue Value, long Cost)> _order = new();

    public long Used { get; private set; }

    public bool TryGet(string key, out TValue value)
    {
        if (_entries.TryGetValue(key, out var node))
        {
            _order.Remove(node);
            _order.AddFirst(node);
            value = node.Value.Value;
            return true;
        }
        value = default!;
        return false;
    }

    public void Put(string key, TValue value, long cost)
    {
        if (_entries.Remove(key, out var old))
        {
            _order.Remove(old);
            Used -= old.Value.Cost;
        }
        _entries[key] = _order.AddFirst((key, value, cost));
        Used += cost;
        while (Used > budget && _order.Last is { } last && last != _order.First)
        {
            _order.RemoveLast();
            _entries.Remove(last.Value.Key);
            Used -= last.Value.Cost;
        }
    }
}
