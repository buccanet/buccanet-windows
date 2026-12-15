using System.Globalization;
using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Xunit;
using static Buccanet.Windows.Tests.Rules.Samples;

namespace Buccanet.Windows.Tests.Rules;

public class ComposerAndMediaTests
{
    [Fact]
    public void EnterSendsShiftEnterBreaksAndCompositionKeepsTheKey()
    {
        Assert.Equal(EnterAction.Send, ComposerRules.OnEnter(shift: false, composing: false));
        Assert.Equal(EnterAction.NewLine, ComposerRules.OnEnter(shift: true, composing: false));
        Assert.Equal(EnterAction.Ignore, ComposerRules.OnEnter(shift: false, composing: true));
    }

    [Fact]
    public void OnlyBlankTextIsRefused()
    {
        Assert.False(ComposerRules.CanSend(" \n\t "));
        Assert.True(ComposerRules.CanSend("  spaced  "));
    }

    [Fact]
    public void AMentionIsTypedAfterAnAtThatStartsAWord()
    {
        Assert.Equal(new MentionQuery(6, "gr"), ComposerRules.ActiveMention("hello @gr", 9));
        Assert.Null(ComposerRules.ActiveMention("mail ada@gr", 11));
        Assert.Null(ComposerRules.ActiveMention("hello @grace hopper", 19));
        var (text, caret) = ComposerRules.InsertMention("hi @gr!", new MentionQuery(3, "gr"), "Grace Hopper");
        Assert.Equal("hi @Grace Hopper !", text);
        Assert.Equal(17, caret);
    }

    [Fact]
    public void MentionCandidatesMatchAnyWord()
    {
        var members = new[] { new MentionName("1", "Grace Hopper"), new MentionName("2", "Ada Lovelace"), new MentionName("3", "Hop Agent") };
        Assert.Equal(["Hop Agent", "Grace Hopper"], ComposerRules.Candidates(members, "hop").Select(m => m.Name));
    }

    [Fact]
    public void PicturesShrinkToTheirLongestSideAndNeverGrow()
    {
        Assert.Equal((1600u, 1200u), MediaRules.Fit(4000, 3000, MediaRules.StandardSide));
        Assert.Equal((800u, 600u), MediaRules.Fit(800, 600, MediaRules.StandardSide));
        Assert.Equal((240.0, 320.0), MediaRules.BubbleBox(3000, 4000, 240, 320));
        Assert.Equal((240.0, 240.0), MediaRules.BubbleBox(null, null, 240, 320));
    }

    [Fact]
    public void VideosStayWithinSixteenMegabytes()
    {
        const ulong limit = 16UL * 1024 * 1024;
        var bitrate = MediaRules.VideoBitrate(TimeSpan.FromMinutes(2), limit);
        Assert.True((bitrate + 128_000) * 120.0 / 8 < limit);
    }

    [Fact]
    public void AWaveformHasAtMostSixtyFourPointsWithItsPeaks()
    {
        var levels = Enumerable.Range(0, 640).Select(i => i == 5 ? 1f : 0.1f).ToList();
        var waveform = MediaRules.Waveform(levels);
        Assert.Equal(64, waveform.Length);
        Assert.Equal(255, waveform[0]);
        Assert.Equal(26, waveform[1]);
    }

    [Fact]
    public void SafetyNumbersReadInTwelveGroups()
    {
        var number = string.Concat(Enumerable.Range(0, 60).Select(i => (i % 10).ToString()));
        var lines = RoomRules.SafetyGroups(number).Split('\n');
        Assert.Equal(3, lines.Length);
        Assert.Equal("01234 56789 01234 56789", lines[0]);
    }

    [Fact]
    public void PollsNeedAQuestionAndTwoToTwelveDistinctOptions()
    {
        Assert.False(RoomRules.PollReady("Lunch?", ["Pizza", " pizza ", ""]));
        Assert.True(RoomRules.PollReady("Lunch?", ["Pizza", "Sushi"]));
        Assert.False(RoomRules.PollReady("Lunch?", Enumerable.Range(0, 13).Select(i => i.ToString())));
    }

    [Fact]
    public void CopiedMessagesGoOldestFirst()
    {
        var text = RoomRules.CopiedText(
            [Message("2", 2, "", own: true, text: "second"), Message("1", 1, "", text: "first")], CultureInfo.InvariantCulture, "You");
        Assert.Equal("Ada Lovelace: first\nYou: second", text);
    }

    [Fact]
    public void SearchRangesMarkTheMatchingWords()
    {
        var runs = RoomRules.Highlight("Café au lait", [new TextRange(0, 4), new TextRange(8, 12)]);
        Assert.Equal([("Café", true), (" au ", false), ("lait", true)], runs);
    }

    [Fact]
    public void LongRoomIdsMakeShortNotificationGroups() =>
        Assert.Equal(32, RoomRules.NotificationGroup(new string('r', 90)).Length);

    [Fact]
    public void SizesReadInUnits() =>
        Assert.Equal("1.5 MB", MediaRules.Size(1_572_864, CultureInfo.InvariantCulture, ["B", "KB", "MB", "GB"]));
}

public class ImageEditsTests
{
    [Fact]
    public void AStrokeColoursThePixelsAlongItsPathOnly()
    {
        var pixels = new byte[10 * 10 * 4];
        var stroke = new Stroke([new UnitPoint(0.05, 0.5), new UnitPoint(0.95, 0.5)], 0, 0, 255, 0.2);
        StrokeRasterizer.Draw(pixels, 10, 10, [stroke]);
        Assert.Equal(255, pixels[(5 * 10 + 5) * 4 + 2]);
        Assert.Equal(0, pixels[(0 * 10 + 5) * 4 + 2]);
    }

    [Fact]
    public void CropsBecomePixelsWithinThePicture()
    {
        Assert.Equal((0u, 0u, 100u, 50u), UnitRect.Whole.Pixels(100, 50));
        Assert.Equal((25u, 0u, 50u, 50u), UnitRect.CentredSquare(100, 50).Pixels(100, 50));
        Assert.Equal((0u, 25u, 50u, 50u), UnitRect.CentredSquare(50, 100).Pixels(50, 100));
    }

    [Fact]
    public void TheLimitCountsCharactersAsTheCoreDoes()
    {
        Assert.Equal(3, TextLimit.Count("a👍b"));
        Assert.Equal("a👍", TextLimit.Fit("a👍b", 2));
        Assert.Equal("abc", TextLimit.Fit("abc", 5));
        Assert.Equal("", TextLimit.Fit("abc", 0));
    }

    [Fact]
    public void APasteGetsTheRoomLeftWithTheSelectionItReplaces()
    {
        Assert.Equal(2, TextLimit.Room("abcdefgh", "", 10));
        Assert.Equal(5, TextLimit.Room("abcdefgh", "xyz", 10));
        Assert.Equal(0, TextLimit.Room("abcdefghijk", "", 10));
    }

    [Fact]
    public void TheCountShowsOverTheLastFiveHundredCharacters()
    {
        Assert.False(TextLimit.ShowsCount(15_499, 16_000));
        Assert.True(TextLimit.ShowsCount(15_500, 16_000));
        Assert.True(TextLimit.ShowsCount(16_000, 16_000));
    }

    [Fact]
    public void ARowShowsTheFirstLineCutAfterAHundredCharactersOnACharacterBoundary()
    {
        Assert.Equal("First line", RoomListPreview.FirstLine("First line\nsecond line"));
        var cut = RoomListPreview.FirstLine(new string('w', 16_000));
        Assert.Equal(new string('w', 100) + "…", cut);
        var thumbs = string.Concat(Enumerable.Repeat("👍🏽", 120));
        Assert.Equal(string.Concat(Enumerable.Repeat("👍🏽", 100)) + "…", RoomListPreview.FirstLine(thumbs));
        Assert.Equal("one two", RoomListPreview.OneLine("one\r\ntwo"));
    }
}
