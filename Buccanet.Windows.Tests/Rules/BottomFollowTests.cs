using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class BottomFollowTests
{
    [Fact]
    public void AReaderAtTheEndKeepsFollowingWhileTheRoomMovesWithoutThem()
    {
        Assert.True(BottomFollow.Following(following: false, personMoving: false, fromEnd: 10));
        Assert.True(BottomFollow.Following(following: true, personMoving: false, fromEnd: 800));
    }

    [Fact]
    public void ThePersonMovingAwayStopsFollowingAndOnlyTheEndStartsItAgain()
    {
        Assert.False(BottomFollow.Following(following: true, personMoving: true, fromEnd: 300));
        Assert.False(BottomFollow.Following(following: false, personMoving: false, fromEnd: 300));
        Assert.True(BottomFollow.Following(following: false, personMoving: true, fromEnd: 0));
    }
}
