using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

/// <summary>
/// What the app shows of counts comes from the core's projection of the room, its memory caches stay within their
/// budget, and bursts of timeline changes are laid out once when the UI thread is idle.
/// </summary>
public sealed class ProjectionTests
{
    [Fact]
    public void TheUnreadBadgeShowsTheCountTheRoomCarries()
    {
        var badges = RoomBadges.Of(Samples.Room(unread: 3));
        Assert.True(badges.Unread);
        Assert.Equal(3, badges.Count);
        Assert.False(badges.Mention);
    }

    [Fact]
    public void ARoomMarkedUnreadWithNothingNewShowsADot()
    {
        var badges = RoomBadges.Of(Samples.Room() with { MarkedUnread = true });
        Assert.True(badges.Unread);
        Assert.Equal(-1, badges.Count);
    }

    [Fact]
    public void ARoomReadEverywhereShowsNoBadgeAndAnUnreadMentionShowsItsMark()
    {
        Assert.False(RoomBadges.Of(Samples.Room()).Unread);
        var mentioned = RoomBadges.Of(Samples.Room(unread: 1) with { UnreadMentions = 1, Notifications = NotificationLevel.Mentions });
        Assert.True(mentioned.Mention);
        Assert.True(mentioned.MentionsOnly);
        Assert.False(mentioned.Muted);
    }

    [Fact]
    public void TheCacheKeepsAnEntryAboveItsBudgetAloneAndReplacesAKeyAtItsNewCost()
    {
        var cache = new BoundedCache<string>(10);
        cache.Put("a", "A", 4);
        cache.Put("a", "A2", 6);
        Assert.Equal(6, cache.Used);
        cache.Put("big", "B", 12);
        Assert.False(cache.TryGet("a", out _));
        Assert.True(cache.TryGet("big", out _));
        Assert.Equal(12, cache.Used);
    }

    [Fact]
    public void ABurstOfChangesIsLaidOutOnceWhenIdle()
    {
        var idle = new List<Action>();
        var handled = new List<TimelineChange>();
        var batch = new IdleBatch<TimelineChange>(TimelineChange.Merge, idle.Add, handled.Add);
        batch.Queue(new TimelineChange(TimelineChangeKind.Updated));
        batch.Queue(new TimelineChange(TimelineChangeKind.Newer, FromOthers: 2));
        batch.Queue(new TimelineChange(TimelineChangeKind.Newer, FromOthers: 1, OwnSent: true));
        Assert.Single(idle);
        Assert.Empty(handled);
        idle[0]();
        Assert.Equal(new TimelineChange(TimelineChangeKind.Newer, 3, true), Assert.Single(handled));
        batch.Queue(new TimelineChange(TimelineChangeKind.Reset));
        Assert.Equal(2, idle.Count);
    }

    [Fact]
    public void AResetInABurstWinsOverEveryOtherKind()
    {
        var merged = TimelineChange.Merge(new TimelineChange(TimelineChangeKind.Newer, 1), new TimelineChange(TimelineChangeKind.Reset));
        Assert.Equal(TimelineChangeKind.Reset, merged.Kind);
        Assert.Equal(1, merged.FromOthers);
    }
}
