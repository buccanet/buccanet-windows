using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// Holds the timeline's scroll viewer and stands for it in UI Automation. A screen reader scrolling the timeline is the
/// person moving the view, as the wheel or the keys are, so the view stops following the newest message while they
/// read back. WinUI seals the scroll viewer, so its scroll pattern is answered here.
/// </summary>
public sealed partial class TimelineScroller : Grid
{
    /// <summary>The person asked to move the view through UI Automation; raised before the view moves.</summary>
    public event Action? PersonScrolled;

    internal ScrollViewer Viewer => Children.OfType<ScrollViewer>().Single();

    protected override AutomationPeer OnCreateAutomationPeer() => new TimelineScrollerPeer(this);

    /// <summary>Moves the view as a screen reader asked, saying first that the person moved it.</summary>
    internal void ScrollAsAsked(double? horizontal, double? vertical)
    {
        var viewer = Viewer;
        var moves = (horizontal is { } x && Math.Abs(x - viewer.HorizontalOffset) >= 1) || (vertical is { } y && Math.Abs(y - viewer.VerticalOffset) >= 1);
        if (!moves) return;
        PersonScrolled?.Invoke();
        viewer.ChangeView(horizontal, vertical, null, true);
    }
}

/// <summary>
/// The timeline's scroll pattern, answered from the scroll viewer's offsets, so every scroll a screen reader asks for
/// passes through <see cref="TimelineScroller.ScrollAsAsked"/>. The viewer itself is in the raw view only, so screen
/// readers find this pattern above the messages.
/// </summary>
public sealed partial class TimelineScrollerPeer(TimelineScroller owner) : FrameworkElementAutomationPeer(owner), IScrollProvider
{
    private ScrollViewer Viewer => owner.Viewer;

    protected override object GetPatternCore(PatternInterface patternInterface) =>
        patternInterface == PatternInterface.Scroll ? this : base.GetPatternCore(patternInterface);

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;

    protected override string GetClassNameCore() => nameof(TimelineScroller);

    public bool HorizontallyScrollable => Viewer.ScrollableWidth > 0;

    public double HorizontalScrollPercent => ScrollSteps.Percent(Viewer.HorizontalOffset, Viewer.ScrollableWidth);

    public double HorizontalViewSize => ScrollSteps.ViewSize(Viewer.ViewportWidth, Viewer.ExtentWidth);

    public bool VerticallyScrollable => Viewer.ScrollableHeight > 0;

    public double VerticalScrollPercent => ScrollSteps.Percent(Viewer.VerticalOffset, Viewer.ScrollableHeight);

    public double VerticalViewSize => ScrollSteps.ViewSize(Viewer.ViewportHeight, Viewer.ExtentHeight);

    public void Scroll(ScrollAmount horizontalAmount, ScrollAmount verticalAmount) =>
        owner.ScrollAsAsked(
            ScrollSteps.After(Step(horizontalAmount), Viewer.HorizontalOffset, Viewer.ViewportWidth, Viewer.ScrollableWidth),
            ScrollSteps.After(Step(verticalAmount), Viewer.VerticalOffset, Viewer.ViewportHeight, Viewer.ScrollableHeight));

    public void SetScrollPercent(double horizontalPercent, double verticalPercent) =>
        owner.ScrollAsAsked(ScrollSteps.At(horizontalPercent, Viewer.ScrollableWidth), ScrollSteps.At(verticalPercent, Viewer.ScrollableHeight));

    private static ScrollStep Step(ScrollAmount amount) => amount switch
    {
        ScrollAmount.LargeDecrement => ScrollStep.LargeBack,
        ScrollAmount.SmallDecrement => ScrollStep.SmallBack,
        ScrollAmount.LargeIncrement => ScrollStep.LargeForward,
        ScrollAmount.SmallIncrement => ScrollStep.SmallForward,
        _ => ScrollStep.None,
    };
}
