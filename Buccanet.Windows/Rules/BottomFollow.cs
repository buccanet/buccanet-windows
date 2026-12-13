namespace Buccanet.Windows.Rules;

/// <summary>
/// Whether the reader follows the end of a room. Reaching the end starts following; only scrolling up stops it. Rows
/// added below while the view catches up leave the reader short of the end for a moment, which keeps them following,
/// so a burst of messages never strands a reader who was at the bottom.
/// </summary>
public static class BottomFollow
{
    private const double Slack = 24;

    /// <param name="following">Whether the reader followed the end before this change of view.</param>
    /// <param name="previousOffset">The vertical offset before the change.</param>
    /// <param name="offset">The vertical offset now.</param>
    /// <param name="scrollable">How far the content scrolls now.</param>
    public static bool Following(bool following, double previousOffset, double offset, double scrollable)
    {
        if (offset >= scrollable - Slack) return true;
        return following && offset >= previousOffset;
    }
}
