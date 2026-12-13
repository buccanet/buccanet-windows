using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class ScrollStepsTests
{
    [Fact]
    public void AScreenReaderScrollIsThePersonMovingTheView()
    {
        var top = ScrollSteps.At(0, scrollable: 2000);
        Assert.Equal(0, top);
        Assert.False(BottomFollow.Following(following: true, personMoving: true, fromEnd: 2000 - top!.Value));
        Assert.Null(ScrollSteps.At(ScrollSteps.NoScroll, 2000));
    }

    [Fact]
    public void StepsAndPercentagesStayWithinTheRoom()
    {
        Assert.Equal(1400, ScrollSteps.After(ScrollStep.LargeBack, offset: 2000, viewport: 600, scrollable: 2000));
        Assert.Equal(0, ScrollSteps.After(ScrollStep.SmallBack, offset: 20, viewport: 600, scrollable: 2000));
        Assert.Equal(2000, ScrollSteps.After(ScrollStep.LargeForward, offset: 1800, viewport: 600, scrollable: 2000));
        Assert.Equal(50, ScrollSteps.Percent(1000, 2000));
        Assert.Equal(ScrollSteps.NoScroll, ScrollSteps.Percent(0, 0));
        Assert.Equal(25, ScrollSteps.ViewSize(500, 2000));
    }
}
