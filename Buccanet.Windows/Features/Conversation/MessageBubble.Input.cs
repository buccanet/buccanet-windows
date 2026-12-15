using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// How a bubble answers the person: right click, the Menu key or the hover button open its actions, a double tap on
/// touch reacts, and a swipe to the right on touch replies once it passes the threshold.
/// </summary>
public sealed partial class MessageBubble
{
    private const double SwipeThreshold = 56;
    private const double SwipeLimit = 80;
    private const ManipulationModes Swipeable = ManipulationModes.TranslateX | ManipulationModes.TranslateRailsX | ManipulationModes.System;

    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (_message is null || _host is null) return;
        args.Handled = true;
        global::Windows.Foundation.Point? at = args.TryGetPosition(this, out var point) ? point : null;
        _host.OpenMenu(this, _message, at);
    }

    private void OnHoverMenu(object sender, RoutedEventArgs e)
    {
        if (_message is not null) _host?.OpenMenu(this, _message, null);
    }

    /// <summary>
    /// A finger on a bubble swipes it to reply, reacts with a double tap and copies from the menu it holds open, as on
    /// a phone: the text takes no selection from it, so the text's own double tap, which selects a word, never takes
    /// the gesture. The mouse and the pen select the text directly: the bubble takes no swipe from them, which would
    /// take their drag from the text.
    /// </summary>
    private void OnPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        var touch = e.Pointer.PointerDeviceType == PointerDeviceType.Touch;
        Body.IsTextSelectionEnabled = !touch;
        ManipulationMode = touch ? Swipeable : ManipulationModes.System;
        if (!touch && _host?.Selecting != true) HoverMenuButton.Visibility = Visibility.Visible;
    }

    private void OnPointerExited(object sender, PointerRoutedEventArgs e) => HoverMenuButton.Visibility = Visibility.Collapsed;

    private void OnDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        Core.TraceLog.Write($"bubble: double tapped by {e.PointerDeviceType} on {_message?.Id}");
        if (e.PointerDeviceType != PointerDeviceType.Touch || _message is null) return;
        e.Handled = true;
        _host?.QuickReact(_message);
    }

    /// <summary>The box follows the selection; checking or clearing it by any input changes the selection once.</summary>
    private void OnSelectToggled(object sender, RoutedEventArgs e)
    {
        if (_message is null || _host is null) return;
        if ((SelectBox.IsChecked == true) != _host.IsSelected(_message.Id)) _host.ToggleSelected(_message);
    }

    private void OnRetry(object sender, RoutedEventArgs e)
    {
        if (_message is not null) _host?.Retry(_message);
    }

    private void OnDiscard(object sender, RoutedEventArgs e)
    {
        if (_message is not null) _host?.Discard(_message);
    }

    private void OnQuote(object sender, RoutedEventArgs e)
    {
        Core.TraceLog.Write($"bubble: quote pressed on {_message?.Id}");
        if (_message?.ReplyTo is not { } quote || !Quotes.Leads(quote)) return;
        if (quote.Origin is { } origin) _host?.OpenAt(origin.RoomId, quote.Id);
        else _host?.JumpTo(quote.Id);
    }

    private void OnAuthorTapped(object sender, TappedRoutedEventArgs e)
    {
        if (_message is not null) _host?.OpenMember(_message.SenderDeviceId);
    }

    private void OnSwipeStarted(object sender, ManipulationStartedRoutedEventArgs e)
    {
        if (e.PointerDeviceType != PointerDeviceType.Touch || _message is null || _host?.Selecting == true)
        {
            Core.TraceLog.Write($"bubble: swipe refused to {e.PointerDeviceType} on {_message?.Id}");
            e.Complete();
            return;
        }
        Core.TraceLog.Write($"bubble: swipe started by {e.PointerDeviceType} on {_message?.Id}");
    }

    /// <summary>The bubble follows the finger to the right, with resistance past the threshold, and the reply icon fades in.</summary>
    private void OnSwipeDelta(object sender, ManipulationDeltaRoutedEventArgs e)
    {
        var x = Math.Clamp(e.Cumulative.Translation.X, 0, SwipeLimit);
        SwipeShift.X = x;
        SwipeReplyIcon.Opacity = Math.Min(1, x / SwipeThreshold);
        e.Handled = true;
    }

    private void OnSwipeCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
    {
        var replied = SwipeShift.X >= SwipeThreshold;
        Core.TraceLog.Write(FormattableString.Invariant($"bubble: swipe ended at {SwipeShift.X:0} with the reply icon at {SwipeReplyIcon.Opacity:0.00} on {_message?.Id}"));
        SwipeShift.X = 0;
        SwipeReplyIcon.Opacity = 0;
        if (replied && _message is not null)
        {
            _host?.ReplyTo(_message);
            Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.FromElement(this)?
                .RaiseNotificationEvent(
                    Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationKind.ActionCompleted,
                    Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationProcessing.ImportantMostRecent,
                    Strings.Get("ReplyingNotice"),
                    "reply");
        }
    }
}
