namespace Buccanet.Windows.Rules;

/// <summary>
/// Work that comes in bursts, done once the UI thread is idle: each piece queued before then merges into the one
/// waiting, and a single pass handles the merged piece.
/// </summary>
public sealed class IdleBatch<T>(Func<T, T, T> merge, Action<Action> whenIdle, Action<T> handle) where T : class
{
    private T? _queued;

    public void Queue(T piece)
    {
        var first = _queued is null;
        _queued = _queued is null ? piece : merge(_queued, piece);
        if (first) whenIdle(Flush);
    }

    private void Flush()
    {
        var piece = _queued;
        _queued = null;
        if (piece is not null) handle(piece);
    }
}
