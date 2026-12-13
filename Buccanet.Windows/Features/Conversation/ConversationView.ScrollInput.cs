using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// Whether the person is the one moving the timeline: the wheel turned up, keys that move up, a press on the scroll bar
/// or a touch pan. The view also moves by itself as rows arrive and settle, which must not count as the person
/// leaving the end of the room.
/// </summary>
public sealed partial class ConversationView
{
    private bool _pressed;
    private bool _manipulating;
    private bool _nudged;

    private bool PersonMoving => _pressed || _manipulating || _nudged;

    private void AttachScrollInput()
    {
        Scroller.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(OnWheel), true);
        Scroller.AddHandler(KeyDownEvent, new KeyEventHandler(OnScrollKey), true);
        Scroller.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => _pressed = true), true);
        Scroller.AddHandler(PointerReleasedEvent, new PointerEventHandler((_, _) => _pressed = false), true);
        Scroller.AddHandler(PointerCaptureLostEvent, new PointerEventHandler((_, _) => _pressed = false), true);
        Scroller.DirectManipulationStarted += (_, _) => _manipulating = true;
        Scroller.DirectManipulationCompleted += (_, _) => _manipulating = false;
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        if (e.GetCurrentPoint(Scroller).Properties.MouseWheelDelta > 0) _nudged = true;
    }

    private void OnScrollKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Up or VirtualKey.PageUp or VirtualKey.Home or VirtualKey.GamepadDPadUp) _nudged = true;
    }

    /// <summary>A wheel turn or a key press moves the view once; its final change ends it.</summary>
    private void EndNudge(bool intermediate)
    {
        if (!intermediate) _nudged = false;
    }
}
