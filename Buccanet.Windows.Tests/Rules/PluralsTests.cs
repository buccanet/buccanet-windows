using System.Globalization;
using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class PluralsTests
{
    private static readonly CultureInfo English = new("en-US");
    private static readonly CultureInfo French = new("fr-FR");

    [Theory]
    [InlineData(0, "PollVotesMany", "PollVotesOne")]
    [InlineData(1, "PollVotesOne", "PollVotesOne")]
    [InlineData(2, "PollVotesMany", "PollVotesMany")]
    public void EnglishTakesTheSingularForOneAndFrenchForZeroAndOne(long count, string english, string french)
    {
        Assert.Equal(english, Plurals.Key("PollVotes", count, English));
        Assert.Equal(french, Plurals.Key("PollVotes", count, French));
    }
}
