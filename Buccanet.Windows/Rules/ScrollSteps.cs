namespace Buccanet.Windows.Rules;

/// <summary>A step a screen reader asks the timeline to scroll by, as the UI Automation scroll pattern names them.</summary>
public enum ScrollStep
{
    LargeBack,
    SmallBack,
    None,
    LargeForward,
    SmallForward,
}

/// <summary>
/// The arithmetic of the timeline's scroll pattern, for screen readers: percentages of the scrollable range, the share
/// of the content in view, and where a step or a percentage takes the view.
/// </summary>
public static class ScrollSteps
{
    /// <summary>UI Automation's value for an axis that does not scroll, or a percentage left as it is.</summary>
    public const double NoScroll = -1;

    /// <summary>A line of the timeline, about one short message.</summary>
    public const double Line = 48;

    public static double Percent(double offset, double scrollable) => scrollable > 0 ? Math.Clamp(offset / scrollable * 100, 0, 100) : NoScroll;

    public static double ViewSize(double viewport, double extent) => extent > 0 ? Math.Min(100, viewport / extent * 100) : 100;

    /// <summary>The offset a step takes the view to, kept within the scrollable range.</summary>
    public static double After(ScrollStep step, double offset, double viewport, double scrollable)
    {
        var moved = step switch
        {
            ScrollStep.LargeBack => offset - viewport,
            ScrollStep.SmallBack => offset - Line,
            ScrollStep.LargeForward => offset + viewport,
            ScrollStep.SmallForward => offset + Line,
            _ => offset,
        };
        return Math.Clamp(moved, 0, Math.Max(0, scrollable));
    }

    /// <summary>The offset a percentage asks for, or null when the percentage leaves the axis as it is.</summary>
    public static double? At(double percent, double scrollable) =>
        percent == NoScroll ? null : Math.Clamp(percent, 0, 100) / 100 * Math.Max(0, scrollable);
}
