using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class QuotesTests
{
    [Fact]
    public void AQuoteOfThePersonsOwnMessageSaysYou()
    {
        Assert.Equal("You", Quotes.Author(new Quote("m1", "Ada Lovelace", "Hello", true, false, true), "You"));
        Assert.Equal("Grace Hopper", Quotes.Author(new Quote("m2", "Grace Hopper", "Hi", true, false, false), "You"));
    }
}
