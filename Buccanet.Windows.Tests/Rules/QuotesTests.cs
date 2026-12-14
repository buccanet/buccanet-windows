using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class QuotesTests
{
    [Fact]
    public void AQuoteOfThePersonsOwnMessageSaysYou()
    {
        Assert.Equal("You", Quotes.Author(new Quote("m1", "Ada Lovelace", "Hello", true, false, true, null), "You"));
        Assert.Equal("Grace Hopper", Quotes.Author(new Quote("m2", "Grace Hopper", "Hi", true, false, false, null), "You"));
    }

    [Fact]
    public void AQuoteBroughtFromAnotherRoomNamesItAndLeadsThere()
    {
        var post = new Quote("m3", "Grace Hopper", "The launch is on Friday", false, false, false, new QuoteOrigin("announcements", "Announcements"));
        Assert.Equal("Grace Hopper · Announcements", Quotes.Heading(post, "You"));
        Assert.True(Quotes.Leads(post));
        Assert.False(Quotes.Leads(post with { Deleted = true }));
        Assert.False(Quotes.Leads(post with { Origin = null }));
        Assert.Equal("Grace Hopper", Quotes.Heading(post with { Origin = new QuoteOrigin("direct", null) }, "You"));
    }
}
