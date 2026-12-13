using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// Makes the element of each timeline row for the virtualising repeater: bubbles for messages, notes for dates,
/// the unread line and what happened. Elements scrolled away are kept and reused for the next rows.
/// </summary>
public sealed partial class TimelineFactory(IBubbleHost host) : IElementFactory
{
    private readonly Stack<MessageBubble> _bubbles = new();
    private readonly Stack<TimelineNote> _notes = new();

    public UIElement GetElement(ElementFactoryGetArgs args)
    {
        if (args.Data is MessageRow row)
        {
            var bubble = _bubbles.Count > 0 ? _bubbles.Pop() : new MessageBubble();
            bubble.Show(row, host);
            return bubble;
        }
        var note = _notes.Count > 0 ? _notes.Pop() : new TimelineNote();
        note.Show((TimelineRow)args.Data, host.Context.Session.DeviceId);
        return note;
    }

    public void RecycleElement(ElementFactoryRecycleArgs args)
    {
        switch (args.Element)
        {
            case MessageBubble bubble:
                _bubbles.Push(bubble);
                break;
            case TimelineNote note:
                _notes.Push(note);
                break;
        }
    }
}
