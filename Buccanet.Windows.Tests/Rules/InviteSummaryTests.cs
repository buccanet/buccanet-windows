using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class InviteSummaryTests
{
    [Fact]
    public void TheLinkExpiryIsReadAsAnInstant()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.Zero), InviteSummary.ExpiresAt("2026-12-20T09:30:00Z"));
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.Zero), InviteSummary.ExpiresAt("2026-12-20T10:30:00+01:00"));
        Assert.Null(InviteSummary.ExpiresAt("soon"));
    }

    [Fact]
    public void ThePreviewSaysHowThePersonGetsInAndHowManyAreThere()
    {
        Assert.Equal("JoinApproval", InviteSummary.DoorKey(approval: true));
        Assert.Equal("JoinOpen", InviteSummary.DoorKey(approval: false));
        Assert.Equal("JoinMembersOne", InviteSummary.MembersKey(1));
        Assert.Equal("JoinMembersMany", InviteSummary.MembersKey(0));
        Assert.Equal("JoinMembersMany", InviteSummary.MembersKey(12));
        Assert.False(InviteSummary.Worth("  "));
        Assert.True(InviteSummary.Worth("https://buccanet.app/join/abc"));
    }
}
