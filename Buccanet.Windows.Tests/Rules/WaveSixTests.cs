using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Xunit;
using static Buccanet.Windows.Tests.Rules.Samples;

namespace Buccanet.Windows.Tests.Rules;

public class WaveSixTests
{
    private static readonly DateTime Now = new(2026, 12, 12, 12, 0, 0);

    [Fact]
    public void AnAuthorKeepsItsColour()
    {
        Assert.Equal(AuthorColors.Index("person-a"), AuthorColors.Index("person-a"));
        Assert.InRange(AuthorColors.Index("person-b"), 0, AuthorColors.Palette.Length - 1);
    }

    [Theory]
    [InlineData("hi 👍🏽", 3)]
    [InlineData("flag 🇫🇷", 5)]
    [InlineData("family 👨‍👩‍👧", 7)]
    public void BackspaceRemovesAWholeGrapheme(string text, int start) =>
        Assert.Equal(start, Graphemes.PreviousBoundary(text, text.Length));

    [Fact]
    public void FrequentAndRecentEmojiComeFirst()
    {
        var uses = new List<EmojiUse>
        {
            new("🎉", 1, Now.AddDays(-30)),
            new("👍🏽", 5, Now.AddDays(-1)),
            new("😂", 1, Now),
        };
        Assert.Equal(["👍🏽", "😂", "🎉"], EmojiRecents.Ranked(uses, Now));
        var used = EmojiRecents.Used(uses, "🎉", Now);
        Assert.Equal(2, used.Single(use => use.Emoji == "🎉").Count);
    }

    [Fact]
    public void TheCacheDropsTheLeastRecentlyUsedPastItsBudget()
    {
        var cache = new BoundedCache<string>(10);
        cache.Put("a", "A", 4);
        cache.Put("b", "B", 4);
        Assert.True(cache.TryGet("a", out _));
        cache.Put("c", "C", 4);
        Assert.False(cache.TryGet("b", out _));
        Assert.True(cache.TryGet("a", out _));
        Assert.Equal(8, cache.Used);
    }

    [Fact]
    public void APageSaysItsTitleDescriptionAndImage()
    {
        const string html = "<html><head><title>Fallback</title><meta property=\"og:title\" content=\"Buccanet &amp; friends\">" +
            "<meta name='description' content='Chats where agents and people talk.'><meta property=\"og:image\" content=\"/card.png\"></head></html>";
        var summary = LinkPreviews.Read(html, new Uri("https://buccanet.com/blog/post"));
        Assert.Equal("Buccanet & friends", summary.Title);
        Assert.Equal("Chats where agents and people talk.", summary.Description);
        Assert.Equal("https://buccanet.com/card.png", summary.Image);
        Assert.Equal("https://buccanet.com", LinkPreviews.FirstLink("see https://buccanet.com, or mail a@b.co"));
    }

    [Fact]
    public void RecordingComesBeforeTypingAndOnlineOnlyInDirectChats()
    {
        var grace = new MemberInfo("g", "Grace Hopper", DeviceKind.Human, false, "p2", null, false, false, false, true);
        var room = Room() with { Members = [grace] };
        Activity Activity(bool typing, bool recording, Presence presence) => new("g", presence, typing, recording, null, null);
        Assert.Equal(StatusKind.Recording, Typing.Status([Activity(true, true, Presence.Online)], room).Kind);
        Assert.Equal(StatusKind.Typing, Typing.Status([Activity(true, false, Presence.Online)], room).Kind);
        Assert.Equal(StatusKind.Members, Typing.Status([Activity(false, false, Presence.Online)], room).Kind);
        Assert.Equal(StatusKind.Online, Typing.Status([Activity(false, false, Presence.Online)], room with { Peer = "p2" }).Kind);
    }

    [Fact]
    public void APollClosesAtItsDeadline()
    {
        var poll = new PollView("Lunch?", [], false, false, 0, 1_000);
        Assert.False(RoomRules.PollClosed(poll, 999));
        Assert.True(RoomRules.PollClosed(poll, 1_000));
    }
}

public class PeopleTests
{
    [Fact]
    public void InvitablePeopleAreContactsFirstThenPeopleMetOnceEach()
    {
        var contacts = new[]
        {
            new Contact("p1", "Zoe", DeviceKind.Human, [], false, null, true),
            new Contact("p2", "Blocked", DeviceKind.Human, [], true, null, true),
            new Contact("p3", "No mailbox", DeviceKind.Human, [], false, null, false),
        };
        var room = Samples.Room() with
        {
            Members =
            [
                new MemberInfo("d1", "Zoe", DeviceKind.Human, false, "p1", null, false, false, false, true),
                new MemberInfo("d4", "Ada", DeviceKind.Agent, false, "p4", null, false, false, false, true),
                new MemberInfo("d5", "Me", DeviceKind.Human, false, "p5", null, false, true, false, true),
            ],
        };
        var people = People.Invitable(contacts, [room]);
        Assert.Equal(["p1", "p4"], people.Select(p => p.PersonId));
        Assert.True(people[0].Contact);
        Assert.False(people[1].Contact);
    }
}

public class RoomNameTests
{
    [Fact]
    public void ADirectChatTakesThePeerNameAndAGroupItsTitle()
    {
        Assert.Equal("Grace Hopper", Buccanet.Windows.Core.RoomDirectory.DisplayName(Samples.Room() with { Title = null, Peer = "p2", PeerName = "Grace Hopper" }));
        Assert.Equal("Launch", Buccanet.Windows.Core.RoomDirectory.DisplayName(Samples.Room()));
        Assert.Null(Buccanet.Windows.Core.RoomDirectory.DisplayName(Samples.Room() with { Title = " " }));
    }
}

public class LeavingTests
{
    [Fact]
    public void TheOnlyAdminChoosesASuccessorAmongTheOthers()
    {
        MemberInfo Member(string id, bool admin, bool own) => new(id, id, DeviceKind.Human, admin, id, null, false, own, false, true);
        var room = Samples.Room() with { Admin = true, Members = [Member("me", true, true), Member("grace", false, false)] };
        Assert.Equal(["grace"], RoomRules.Successors(room).Select(m => m.DeviceId));
        Assert.Empty(RoomRules.Successors(room with { Members = [Member("me", true, true), Member("grace", true, false)] }));
        Assert.Empty(RoomRules.Successors(room with { Admin = false }));
        Assert.Empty(RoomRules.Successors(room with { Members = [Member("me", true, true)] }));
    }
}
