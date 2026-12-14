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
            _placePace.Tick += (_, _) =>
            {
                // A view taken out of the window keeps no place to report.
                if (IsLoaded) PlaceSettled?.Invoke(Place());
            };
            Unloaded += (_, _) => _placePace?.Stop();
        }
        _placePace.Start();
    }

    /// <summary>Stops a report still waiting, as the room changes under it; the next room reports its own place.</summary>
    private void ForgetPendingPlace() => _placePace?.Stop();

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

    /// <summary>
    /// The message whose bubble reaches the top of the view, among the bubbles the timeline laid out now. They are read
    /// from the timeline's children, which stay valid while its rows change, where asking it for an element by index
    /// can meet an index its rows no longer have.
    /// </summary>
    private string? MessageAtTop()
    {
        var height = Scroller.ViewportHeight;
        string? found = null;
        var best = double.MaxValue;
        for (var child = 0; child < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(Timeline); child++)
        {
            if (Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(Timeline, child) is not MessageBubble { MessageId: { } id } bubble) continue;
            var top = bubble.TransformToVisual(Scroller).TransformPoint(new Point(0, 0)).Y;
            if (top + bubble.ActualHeight <= 0 || top >= height || top >= best) continue;
            best = top;
            found = id;
        }
        return found;
    }
}
