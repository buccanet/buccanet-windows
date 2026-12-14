using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class NotificationRulesTests
{
    [Fact]
    public void ARoomsNotificationKeepsItsLastThreeLinesWithAReplyBox()
    {
        var kept = new List<string>();
        foreach (var line in new[] { "Grace: one", "Grace: two", "Grace: three" }) NotificationRules.ForMessage("Launch plan", line, kept, locked: false, "Buccanet");
        var notice = NotificationRules.ForMessage("Launch plan", "Grace: four", kept, locked: false, "Buccanet");
        Assert.Equal("Launch plan", notice.Title);
        Assert.Equal(["Grace: two", "Grace: three", "Grace: four"], notice.Lines);
        Assert.True(notice.Reply);
    }

    [Fact]
    public void ALockedRoomSaysOnlyThatAMessageCameWithNoReply()
    {
        var notice = NotificationRules.ForMessage("Launch plan", "New message", [], locked: true, "Buccanet");
        Assert.Equal("Buccanet", notice.Title);
        Assert.Equal(["New message"], notice.Lines);
        Assert.False(notice.Reply);
    }

    [Fact]
    public void AClickRepliesWithTheTextTypedElseOpensTheRoom()
    {
        var reply = new Dictionary<string, string> { ["room"] = "r1", ["action"] = "reply" };
        Assert.Equal(new NoticeAnswer.Reply("r1", "On my way"), NotificationRules.Answer(reply, new Dictionary<string, string> { ["reply"] = "On my way" }));
        Assert.Equal(new NoticeAnswer.Open("r1"), NotificationRules.Answer(reply, new Dictionary<string, string> { ["reply"] = "   " }));
        Assert.Equal(new NoticeAnswer.Open("r1"), NotificationRules.Answer(new Dictionary<string, string> { ["room"] = "r1" }, new Dictionary<string, string>()));
        Assert.IsType<NoticeAnswer.Nothing>(NotificationRules.Answer(new Dictionary<string, string>(), new Dictionary<string, string>()));
    }
}
