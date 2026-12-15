using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class MotionTests
{
    [Fact]
    public void MovementsAreShortAndSayWhatChanged()
    {
        Assert.InRange(Motion.Pill.TotalMilliseconds, 100, 250);
        Assert.InRange(Motion.Viewer.TotalMilliseconds, 100, 300);
        Assert.InRange(Motion.PillFrom, 0.7f, 0.95f);
        Assert.InRange(Motion.Highlight.TotalSeconds, 1, 2);
    }

    [Fact]
    public void FewerAnimationsMeansNoMovementAtAll()
    {
        Assert.False(Motion.Moves(reduced: true));
        Assert.True(Motion.Moves(reduced: false));
    }

    [Fact]
    public void ASwipedMessageSpringsBackInAQuarterOfASecond() => Assert.Equal(TimeSpan.FromMilliseconds(250), Motion.SwipeBack);
}
