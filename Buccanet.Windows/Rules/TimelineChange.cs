namespace Buccanet.Windows.Rules;

public enum TimelineChangeKind
{
    Reset,
    Older,
    Newer,
    Updated,
}

/// <param name="FromOthers">New messages of others at the end, which count on the jump button while the person reads above.</param>
/// <param name="OwnSent">The person just wrote a message, so the view follows it down.</param>
public sealed record TimelineChange(TimelineChangeKind Kind, int FromOthers = 0, bool OwnSent = false)
{
    /// <summary>
    /// Two changes of one burst as one: the widest kind wins, from a reset to an update, the new messages of others
    /// add up, and a message the person sent in it still takes the view down.
    /// </summary>
    public static TimelineChange Merge(TimelineChange queued, TimelineChange change) =>
        new((TimelineChangeKind)Math.Min((int)queued.Kind, (int)change.Kind), queued.FromOthers + change.FromOthers, queued.OwnSent || change.OwnSent);
}
