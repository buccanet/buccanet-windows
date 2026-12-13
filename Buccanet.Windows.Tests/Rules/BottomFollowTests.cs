using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class BottomFollowTests
{
    [Fact]
    public void AReaderAtTheEndKeepsFollowingWhileABurstGrowsTheRoom()
    {
        Assert.True(BottomFollow.Following(following: false, previousOffset: 0, offset: 990, scrollable: 1000));
        Assert.True(BottomFollow.Following(following: true, previousOffset: 1000, offset: 1000, scrollable: 1800));
        Assert.True(BottomFollow.Following(following: true, previousOffset: 1000, offset: 1400, scrollable: 2600));
    }

    [Fact]
    public void ScrollingUpStopsFollowingAndOnlyTheEndStartsItAgain()
    {
        Assert.False(BottomFollow.Following(following: true, previousOffset: 1000, offset: 700, scrollable: 1000));
        Assert.False(BottomFollow.Following(following: false, previousOffset: 700, offset: 900, scrollable: 1000));
        Assert.True(BottomFollow.Following(following: false, previousOffset: 900, offset: 1000, scrollable: 1000));
    }
}
