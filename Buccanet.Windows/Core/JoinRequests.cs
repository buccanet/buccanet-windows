using Buccanet.Sdk;

namespace Buccanet.Windows.Core;

/// <summary>
/// The requests to join the rooms this device administers, as the person sees them: read once the relay answers,
/// then kept in step with each request that comes, each decision, and each room this device leaves.
/// </summary>
public sealed class JoinRequests
{
    private readonly List<PendingJoin> _waiting = new();

    public IReadOnlyList<PendingJoin> All => _waiting;

    public IEnumerable<PendingJoin> Of(string roomId) => _waiting.Where(request => request.RoomId == roomId);

    public void Replace(IEnumerable<PendingJoin> waiting)
    {
        _waiting.Clear();
        _waiting.AddRange(waiting);
    }

    /// <summary>A request that came; the same request asked again stays once.</summary>
    public void Add(PendingJoin request)
    {
        if (_waiting.All(known => known.RequestId != request.RequestId)) _waiting.Add(request);
    }

    /// <summary>A request an admin answered, here or on another device.</summary>
    public void Close(string requestId) => _waiting.RemoveAll(request => request.RequestId == requestId);

    /// <summary>A room this device left or was removed from: none of its requests waits for this device any more.</summary>
    public void ForgetRoom(string roomId) => _waiting.RemoveAll(request => request.RoomId == roomId);
}
