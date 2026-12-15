using Buccanet.Windows.Localization;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// A swipe to the right on touch: the bubble follows the finger up to 80 px with the reply icon fading in, replies
/// once past 56 px, and springs back to its place in 250 ms whenever the finger lets go, whether it replied or not,
/// and also when Windows takes the finger away or the row shows another message meanwhile.
/// </summary>
public sealed partial class MessageBubble
{
    private const double SwipeThreshold = 56;
    private const double SwipeLimit = 80;

    /// <summary>How far the finger took the bubble in the swipe under way, which decides the reply on letting go.</summary>
    private double _swipe;
    private Storyboard? _springBack;

    /// <summary>A finger taken away by Windows, or a capture lost, ends the swipe where it stands: it springs back.</summary>
    private void AttachSwipe()
    {
        AddHandler(PointerCanceledEvent, new PointerEventHandler((_, _) => SpringBack("canceled")), true);
        AddHandler(PointerCaptureLostEvent, new PointerEventHandler((_, _) => SpringBack("capture lost")), true);
    }

    private void OnSwipeStarted(object sender, ManipulationStartedRoutedEventArgs e)
    {
        if (e.PointerDeviceType != PointerDeviceType.Touch || _message is null || _host?.Selecting == true)
        {
            Core.TraceLog.Write($"bubble: swipe refused to {e.PointerDeviceType} on {_message?.Id}");
            e.Complete();
            return;
        }
        ResetSwipe();
        Core.TraceLog.Write($"bubble: swipe started by {e.PointerDeviceType} on {_message?.Id}");
    }

    /// <summary>The bubble follows the finger to the right, with resistance past the threshold, and the reply icon fades in.</summary>
    private void OnSwipeDelta(object sender, ManipulationDeltaRoutedEventArgs e)
    {
        _swipe = Math.Clamp(e.Cumulative.Translation.X, 0, SwipeLimit);
        SwipeShift.X = _swipe;
        SwipeReplyIcon.Opacity = Math.Min(1, _swipe / SwipeThreshold);
        e.Handled = true;
    }

    private void OnSwipeCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
    {
        var replied = _swipe >= SwipeThreshold;
        Core.TraceLog.Write(FormattableString.Invariant($"bubble: swipe ended at {_swipe:0} with the reply icon at {SwipeReplyIcon.Opacity:0.00} on {_message?.Id}"));
        _swipe = 0;
        SpringBack("let go");
        if (replied && _message is not null) Reply(_message);
    }

    private void Reply(Sdk.ChatMessage message)
    {
        _host?.ReplyTo(message);
        Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.FromElement(this)?
            .RaiseNotificationEvent(
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationKind.ActionCompleted,
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationProcessing.ImportantMostRecent,
                Strings.Get("ReplyingNotice"),
                "reply");
    }

    /// <summary>Brings the bubble back to its place with a short ease out; at once when Windows asks for fewer animations.</summary>
    private void SpringBack(string why)
    {
        if (SwipeShift.X == 0 && SwipeReplyIcon.Opacity == 0) return;
        Core.TraceLog.Write(FormattableString.Invariant($"bubble: swipe springs back from {SwipeShift.X:0} ({why}) on {_message?.Id}"));
        if (!Rules.Motion.Moves(_host?.ReducedMotion == true))
        {
            ResetSwipe();
            return;
        }
        _springBack?.Stop();
        var ease = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 6 };
        var shift = new DoubleAnimation { To = 0, Duration = Rules.Motion.SwipeBack, EasingFunction = ease };
        var fade = new DoubleAnimation { To = 0, Duration = Rules.Motion.SwipeBack };
        Storyboard.SetTarget(shift, SwipeShift);
        Storyboard.SetTargetProperty(shift, "X");
        Storyboard.SetTarget(fade, SwipeReplyIcon);
        Storyboard.SetTargetProperty(fade, "Opacity");
        var story = new Storyboard { Children = { shift, fade } };
        story.Completed += (_, _) =>
        {
            if (_springBack == story) ResetSwipe();
        };
        _springBack = story;
        story.Begin();
    }

    /// <summary>The bubble at its place at once, the spring under way stopped: its values are set before it stops, so they hold.</summary>
    private void ResetSwipe()
    {
        var moved = SwipeShift.X != 0 || _springBack is not null;
        SwipeShift.X = 0;
        SwipeReplyIcon.Opacity = 0;
        _springBack?.Stop();
        _springBack = null;
        if (moved) Core.TraceLog.Write($"bubble: swipe back at 0 on {_message?.Id}");
    }
}
