namespace Buccanet.Windows.Rules;

/// <summary>
/// Whether the reader follows the end of a room. Reaching the end starts following, and only the person moving the
/// view stops it. Rows added below and the layout settling the heights of rows above move the view too, without the
/// person, so a burst of messages never strands a reader who was at the end.
/// </summary>
public static class BottomFollow
{
    private const double Slack = 24;

    /// <param name="following">Whether the reader followed the end before this change of view.</param>
    /// <param name="personMoving">The person is moving the view: wheel, keys, touch or the scroll bar.</param>
    /// <param name="fromEnd">How far the view now stands above the end.</param>
    public static bool Following(bool following, bool personMoving, double fromEnd)
    {
        if (fromEnd <= Slack) return true;
        return following && !personMoving;
    }
}
