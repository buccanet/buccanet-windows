using System.Globalization;
using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class TimeLabelsTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly DateTime Now = new(2026, 12, 11, 15, 30, 0);

    [Fact]
    public void RoomTimeIsAClockTodayThenYesterdayThenAWeekdayThenADate()
    {
        var morning = new DateTime(2026, 12, 11, 9, 5, 0);
        Assert.Equal(morning.ToString("t", English), TimeLabels.RoomTime(morning, Now, English, "Yesterday"));
        Assert.Equal("Yesterday", TimeLabels.RoomTime(new DateTime(2026, 12, 10, 23, 59, 0), Now, English, "Yesterday"));
        Assert.Equal("Monday", TimeLabels.RoomTime(new DateTime(2026, 12, 7, 8, 0, 0), Now, English, "Yesterday"));
        Assert.Equal("12/4/2026", TimeLabels.RoomTime(new DateTime(2026, 12, 4, 8, 0, 0), Now, English, "Yesterday"));
    }

    [Fact]
    public void FrenchUsesItsOwnClockWeekdaysAndDates()
    {
        Assert.Equal("09:05", TimeLabels.RoomTime(new DateTime(2026, 12, 11, 9, 5, 0), Now, French, "Hier"));
        Assert.Equal("lundi", TimeLabels.RoomTime(new DateTime(2026, 12, 7, 8, 0, 0), Now, French, "Hier"));
        Assert.Equal("04/12/2026", TimeLabels.RoomTime(new DateTime(2026, 12, 4, 8, 0, 0), Now, French, "Hier"));
    }

    [Fact]
    public void DaySeparatorsNameTodayYesterdayWeekdaysAndDates()
    {
        Assert.Equal("Today", TimeLabels.DayLabel(Now.AddHours(-1), Now, English, "Today", "Yesterday"));
        Assert.Equal("Yesterday", TimeLabels.DayLabel(Now.AddDays(-1), Now, English, "Today", "Yesterday"));
        Assert.Equal("December 1", TimeLabels.DayLabel(new DateTime(2026, 12, 1), Now, English, "Today", "Yesterday"));
        Assert.Equal("Friday, December 5, 2025", TimeLabels.DayLabel(new DateTime(2025, 12, 5), Now, English, "Today", "Yesterday"));
    }

    [Fact]
    public void MidnightIsCountedFromNow() =>
        Assert.Equal(TimeSpan.FromHours(8.5), TimeLabels.UntilMidnight(Now));

    [Fact]
    public void DurationsReadAsMinutesAndSeconds()
    {
        Assert.Equal("0:07", TimeLabels.Duration(TimeSpan.FromSeconds(7)));
        Assert.Equal("12:05", TimeLabels.Duration(TimeSpan.FromSeconds(725)));
        Assert.Equal("1:00:01", TimeLabels.Duration(TimeSpan.FromSeconds(3601)));
    }

    [Fact]
    public void MessageTimesAreReadInLocalTime()
    {
        var local = TimeLabels.Local("2026-12-11T10:00:00Z");
        Assert.Equal(new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.Zero).ToLocalTime().DateTime, local);
        Assert.Null(TimeLabels.Local(""));
    }
}
