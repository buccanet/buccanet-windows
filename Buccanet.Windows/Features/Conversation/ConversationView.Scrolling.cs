using Buccanet.Windows.Core;
using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// Where the reader is: older pages load as they near the top while the viewport stays put, a message that arrives
/// never pulls them down while they read above, and a button with the count of new messages takes them back.
/// </summary>
public sealed partial class ConversationView
{
    private const double NearEdge = 480;

    /// <summary>Where a message a jump aims at lands: a third of the way down, with what led to it above.</summary>
    private const double FocusRatio = 0.35;
    private bool _atBottom = true;

    /// <summary>A jump is moving the view to its message: until it lands, the view is not following the newest one.</summary>
    private bool _landing;
    private int _newCount;
    private DispatcherQueueTimer? _readPace;

    private void AttachScrolling()
    {
        _readPace = DispatcherQueue.CreateTimer();
        _readPace.Interval = TimeSpan.FromMilliseconds(600);
        _readPace.IsRepeating = false;
        _readPace.Tick += async (_, _) => await MarkReadAsync();
        AttachScrollInput();
    }

    private async void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        TakeStock();
        if (!e.IsIntermediate) _landing = false;
        EndNudge(e.IsIntermediate);
        if (e.IsIntermediate || _timeline is null) return;
        KeepPlaceSoon();
        if (Scroller.VerticalOffset < NearEdge) await _timeline.LoadOlderAsync();
        else if (Scroller.ScrollableHeight - Scroller.VerticalOffset < NearEdge) await _timeline.LoadNewerAsync();
    }

    /// <summary>
    /// Reads where the view stands: following the end, which clears the count and marks the room read, or a viewport
    /// above it, which shows the jump button.
    /// </summary>
    private void TakeStock()
    {
        // The view still at the end while a jump moves it away is not the person following the newest message.
        if (!_landing) _atBottom = BottomFollow.Following(_atBottom, PersonMoving, Scroller.ScrollableHeight - Scroller.VerticalOffset);
        if (_atBottom && _timeline?.GapAfter != true)
        {
            _newCount = 0;
            ShowJump(false);
            _readPace?.Start();
        }
        else if (Scroller.ScrollableHeight - Scroller.VerticalOffset > Scroller.ViewportHeight)
        {
            ShowJump(true);
        }
    }

    /// <summary>
    /// Leaving a room whose end the person had in view records it read at once: the pace only spares the core a call
    /// per message while a burst arrives, and the person saw those messages.
    /// </summary>
    private void ReadBeforeLeaving()
    {
        if (_readPace is not { IsRunning: true } pace) return;
        pace.Stop();
        _ = MarkReadAsync();
    }

    private async Task MarkReadAsync()
    {
        if (!WindowActive || !_atBottom || _timeline is null) return;
        try
        {
            await _timeline.MarkReadAsync();
        }
        catch (Exception)
        {
            // Offline: the next look at the bottom of the room records it.
        }
    }

    private void OnTimelineChanged(TimelineChange change)
    {
        switch (change.Kind)
        {
            case TimelineChangeKind.Reset:
                AfterLayout(Settle);
                break;
            case TimelineChangeKind.Newer when change.OwnSent:
                AfterLayout(() => ToBottom("own message"));
                break;
            case TimelineChangeKind.Newer when _atBottom && _timeline?.GapAfter != true:
                // Decided again once laid out: a jump in between stops the view following the newest message.
                AfterLayout(() =>
                {
                    if (_atBottom && _timeline?.GapAfter != true) ToBottom("newer messages");
                });
                break;
            case TimelineChangeKind.Newer when change.FromOthers > 0:
                _newCount += change.FromOthers;
                ShowJump(true);
                break;
        }
    }

    /// <summary>
    /// After a room opens: at the message a jump aims at, at the first unread one, else at the newest. Moving to a
    /// message reports where the view stands once it lands; a room short enough to show whole does not move, so it is
    /// read once laid out.
    /// </summary>
    private void Settle()
    {
        _atBottom = false;
        AfterLayout(TakeStockWhenWhole);
        KeepPlaceSoon();
        TraceLog.Write($"settle: room={Room?.RoomId} target={_target ?? "none"} resuming={_resuming}");
        if (_target is { } target)
        {
            _target = null;
            Reveal(target, flash: !_resuming, ratio: _resuming ? 0 : FocusRatio);
            _resuming = false;
            return;
        }
        var unread = _timeline!.Rows.IndexFromKey(UnreadRow.UnreadKey);
        if (unread >= 0)
        {
            BringIntoView(unread, 0.1);
            return;
        }
        ToBottom("opened");
    }

    /// <summary>
    /// Reads where a room that shows whole stands. A room that scrolls is read from its view changes instead: read
    /// before a jump lands, the offset left from the rows before would say the end, and the view would then follow it.
    /// </summary>
    private void TakeStockWhenWhole()
    {
        if (Scroller.ScrollableHeight <= 0) TakeStock();
    }

    /// <summary>Goes to the end of the room and follows it from there.</summary>
    /// <param name="why">What asked for it, for the trace log of where the view went.</param>
    private void ToBottom(string why)
    {
        TraceLog.Write($"to bottom: {why}");
        _landing = false;
        _atBottom = true;
        Scroller.UpdateLayout();
        Scroller.ChangeView(null, Scroller.ScrollableHeight, null, true);
        AfterLayout(() =>
        {
            // A room that opened at a target since then keeps its place.
            if (_atBottom) Scroller.ChangeView(null, Scroller.ScrollableHeight, null, true);
            TraceLog.Write($"to bottom laid out: following={_atBottom} offset={Scroller.VerticalOffset:0} of {Scroller.ScrollableHeight:0}");
        });
        _readPace?.Start();
    }

    private async void OnJumpToLatest(object sender, RoutedEventArgs e)
    {
        if (_timeline is null) return;
        await _timeline.LatestAsync();
        _newCount = 0;
        ShowJump(false);
        AfterLayout(() => ToBottom("jump to latest"));
    }

    private void ShowJump(bool shown)
    {
        if (shown && JumpButton.Visibility == Visibility.Collapsed)
        {
            TraceLog.Write($"jump shown: offset={Scroller.VerticalOffset:0} of {Scroller.ScrollableHeight:0}, new={_newCount}");
        }
        JumpButton.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        NewCount.Visibility = _newCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        NewCount.Value = _newCount;
        Optics.Badge(NewCount);
        var name = _newCount > 0 ? Strings.Plural("JumpNew", _newCount, _newCount) : Strings.Get("JumpLatest");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(JumpButton, name);
    }

    /// <summary>
    /// Jumps to a message and highlights it briefly. A message outside the loaded window loads the page that holds it;
    /// the new rows settle on it as their target, so the view lands there once they are laid out.
    /// </summary>
    private async Task RevealAsync(string messageId)
    {
        if (_timeline is null) return;
        if (_timeline.Holds(messageId))
        {
            AfterLayout(() => Reveal(messageId, flash: true, FocusRatio));
            return;
        }
        _target = messageId;
        if (await _timeline.EnsureLoadedAsync(messageId)) return;
        _target = null;
        Context.ShowNotice(Strings.Get("MessageUnavailable"));
    }

    private void Reveal(string messageId, bool flash, double ratio)
    {
        var index = _timeline!.Rows.IndexFromKey(messageId);
        TraceLog.Write($"reveal: message={messageId} row={index} ratio={ratio}");
        if (index < 0) return;
        // The view goes to a message the person asked for: it stops following the newest one, and stays so until it lands.
        _atBottom = false;
        _landing = true;
        var element = BringIntoView(index, ratio);
        if (flash && element is MessageBubble bubble) bubble.Flash();
    }

    private UIElement BringIntoView(int index, double ratio)
    {
        var element = Timeline.GetOrCreateElement(index);
        element.UpdateLayout();
        element.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = ratio, AnimationDesired = false });
        return element;
    }

    /// <summary>The elements the repeater has realized now, around the viewport.</summary>
    private IEnumerable<UIElement> Realized()
    {
        if (_timeline is null) yield break;
        for (var i = 0; i < _timeline.Rows.Count; i++)
        {
            if (Timeline.TryGetElement(i) is { } element) yield return element;
        }
    }

    private void AfterLayout(Action action) => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => action());

    public void JumpTo(string messageId) => _ = RevealAsync(messageId);
}
