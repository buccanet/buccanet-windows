using Buccanet.Windows.Core;
using Windows.Foundation;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>Where the person is in the open room, kept when the app closes and taken up again when it starts.</summary>
public sealed partial class ConversationView
{
    private bool _resuming;

    /// <summary>The open room, with the message at the top of the view while the person reads above the end; null for a locked room.</summary>
    public LastPlace? Place() => _timeline?.Room is { Locked: false } room ? new LastPlace(room.RoomId, _atBottom ? null : MessageAtTop()) : null;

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
