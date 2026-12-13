using Buccanet.Windows.Core;
using Windows.Foundation;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// Where the person is in the open room, kept as the view settles and when the app closes, and taken up again when it
/// starts; a window closed by the system or a crash still finds the place last settled.
/// </summary>
public sealed partial class ConversationView
{
    private bool _resuming;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _placePace;

    /// <summary>The place changed and settled: a room opened or closed, or the view came to rest.</summary>
    public event Action<LastPlace?>? PlaceSettled;

    /// <summary>Reports the place once the view has rested a moment, so scrolling does not write at every step.</summary>
    private void KeepPlaceSoon()
    {
        if (_placePace is null)
        {
            _placePace = DispatcherQueue.CreateTimer();
            _placePace.Interval = TimeSpan.FromSeconds(1);
            _placePace.IsRepeating = false;
            _placePace.Tick += (_, _) => PlaceSettled?.Invoke(Place());
        }
        _placePace.Start();
    }

    /// <summary>The open room, with the message at the top of the view while the person reads above the end; null for a locked room.</summary>
    public LastPlace? Place()
    {
        if (_timeline?.Room is not { Locked: false } room) return null;
        var top = _atBottom ? null : MessageAtTop();
        TraceLog.Write($"place read: following={_atBottom} offset={Scroller.VerticalOffset:0} scrollable={Scroller.ScrollableHeight:0} top={top ?? "none"}");
        return new LastPlace(room.RoomId, top);
    }

    /// <summary>Opens the room where the person left it, the message they read at the top of the view, without a highlight.</summary>
    public void Resume(LastPlace place)
    {
        _resuming = place.MessageId is not null;
        Open(place.RoomId, place.MessageId);
    }

    private string? MessageAtTop()
    {
        for (var index = 0; index < _timeline!.Rows.Count; index++)
        {
            if (Timeline.TryGetElement(index) is not MessageBubble bubble) continue;
            var top = bubble.TransformToVisual(Scroller).TransformPoint(new Point(0, 0)).Y;
            if (top + bubble.ActualHeight > 0) return _timeline.Rows[index].Key;
        }
        return null;
    }
}
