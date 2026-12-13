using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Xunit;
using static Buccanet.Windows.Tests.Rules.Samples;

namespace Buccanet.Windows.Tests.Rules;

public class TimelineTests
{
    [Fact]
    public void ConsecutiveMessagesOfOneAuthorFormARunThatNamesThemOnce()
    {
        var rows = TimelineRows.Build(
            [Message("1", 1, "2026-12-11T10:00:00Z"), Message("2", 2, "2026-12-11T10:01:00Z"), Message("3", 3, "2026-12-11T10:02:00Z", "dev-g")],
            null,
            group: true);
        var bubbles = rows.OfType<MessageRow>().ToList();
        Assert.Equal([RunPosition.First, RunPosition.Last, RunPosition.Single], bubbles.Select(b => b.Position));
        Assert.Equal([true, false, true], bubbles.Select(b => b.ShowAuthor));
    }

    [Fact]
    public void ADayChangeAddsASeparatorAndBreaksTheRun()
    {
        var rows = TimelineRows.Build([Message("1", 1, "2026-12-10T12:00:00Z"), Message("2", 2, "2026-12-11T12:00:00Z")], null, group: false);
        Assert.Equal(2, rows.OfType<DayRow>().Count());
        Assert.All(rows.OfType<MessageRow>(), b => Assert.Equal(RunPosition.Single, b.Position));
    }

    [Fact]
    public void UnreadStartsAtTheFirstMessageOfOthersAfterTheReadSeq()
    {
        var rows = TimelineRows.Build(
            [Message("1", 1, "2026-12-11T10:00:00Z"), Message("2", 2, "2026-12-11T10:01:00Z", own: true), Message("3", 3, "2026-12-11T10:02:00Z"), Message("4", 4, "2026-12-11T10:03:00Z")],
            unreadAfterSeq: 2,
            group: true);
        var unread = rows.FindIndex(r => r is UnreadRow);
        Assert.Equal("3", ((MessageRow)rows[unread + 1]).Message.Id);
        Assert.Equal(2, ((UnreadRow)rows[unread]).Count);
    }

    [Fact]
    public void WhatHappenedStandsApart()
    {
        var joined = Message("2", 2, "2026-12-11T10:01:00Z", system: new SystemEvent.MemberJoined("dev-g", "Grace"));
        var rows = TimelineRows.Build([Message("1", 1, "2026-12-11T10:00:00Z"), joined, Message("3", 3, "2026-12-11T10:02:00Z")], null, true);
        Assert.IsType<SystemRow>(rows[2]);
        Assert.All(rows.OfType<MessageRow>(), b => Assert.Equal(RunPosition.Single, b.Position));
    }

    [Fact]
    public void KeyedSyncKeepsRowsThatStayAndPlacesNewOnes()
    {
        var shown = new List<string> { "a", "b", "c" };
        KeyedSync.Apply(shown, ["z", "a", "c", "d"], s => s);
        Assert.Equal(["z", "a", "c", "d"], shown);
        KeyedSync.Apply(shown, ["d", "a"], s => s);
        Assert.Equal(["d", "a"], shown);
    }

    [Fact]
    public void PreviewsSayWhoWroteAndWhatItIs()
    {
        var mine = RoomListPreview.For(Room(Message("1", 1, "", own: true, text: "line one\nline two")));
        Assert.True(mine.Own);
        Assert.Equal("line one line two", mine.Body);
        var theirs = RoomListPreview.For(Room(Message("1", 1, "", attachments: [Attachment(AttachmentKind.Image)])));
        Assert.Equal(PreviewKind.Photo, theirs.Kind);
        Assert.Equal("Ada", theirs.Author);
        var direct = RoomListPreview.For(Room(Message("1", 1, ""), peer: "person-a"));
        Assert.Equal("", direct.Author);
    }

    [Fact]
    public void ADraftAndALockReplaceThePreview()
    {
        Assert.Equal(PreviewKind.Draft, RoomListPreview.For(Room(Message("1", 1, ""), draft: "half written")).Kind);
        Assert.Equal(PreviewKind.Locked, RoomListPreview.For(Room(Message("1", 1, ""), draft: "x", locked: true)).Kind);
    }

    [Fact]
    public void TheUnreadFilterTakesMarkedRoomsToo()
    {
        Assert.True(RoomFilter.Unread.Matches(Room(unread: 2)));
        Assert.True(RoomFilter.Unread.Matches(Room() with { MarkedUnread = true }));
        Assert.False(RoomFilter.Unread.Matches(Room()));
        Assert.False(RoomFilter.Groups.Matches(Room(peer: "p")));
        Assert.Empty(RoomFilter.Visible([Room() with { Archived = true }], RoomFilter.All, archive: false));
    }
}

public class TypingTests
{
    [Fact]
    public void OthersTypingAreNamedAndOwnDevicesLeftOut()
    {
        var room = Samples.Room() with
        {
            Members =
            [
                new MemberInfo("me-2", "Me Laptop", DeviceKind.Human, false, "p1", null, false, true, false, false),
                new MemberInfo("g", "Grace Hopper", DeviceKind.Human, false, "p2", null, false, false, false, true),
            ],
        };
        var activity = new[]
        {
            new Activity("me-2", Presence.Online, true, false, null, null),
            new Activity("g", Presence.Online, true, false, null, null),
        };
        Assert.Equal(["Grace"], Typing.Names(activity, room));
    }
}

public class EmojiCatalogueTests
{
    [Fact]
    public void ReactionsAreFoundInEnglishAndFrenchWithoutAccents()
    {
        Assert.Contains(EmojiCatalogue.Find("coeur"), entry => entry.Emoji == "❤️");
        Assert.Contains(EmojiCatalogue.Find("fete"), entry => entry.Emoji == "🎉");
        Assert.Contains(EmojiCatalogue.Find("thumbs up"), entry => entry.Emoji == "👍");
        Assert.Equal(EmojiCatalogue.All.Length, EmojiCatalogue.Find("").Count());
    }
}
