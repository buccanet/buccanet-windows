using Buccanet.Windows.Rules;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class MessageTextTests
{
    [Theory]
    [InlineData("See https://buccanet.com.", "https://buccanet.com")]
    [InlineData("(see https://en.wikipedia.org/wiki/Rust_(language))", "https://en.wikipedia.org/wiki/Rust_(language)")]
    [InlineData("go to www.buccanet.com!", "https://www.buccanet.com")]
    [InlineData("\"https://a.example/path?\"", "https://a.example/path")]
    public void LinksLeaveOutTheSentencePunctuation(string text, string target)
    {
        var link = Assert.Single(LinkDetector.Find(text));
        Assert.Equal(LinkKind.Web, link.Kind);
        Assert.Equal(target, link.Target);
    }

    [Fact]
    public void EmailsAndPhonesBecomeLinks()
    {
        var links = LinkDetector.Find("Write to ada@example.org, or call +33 6 12 34 56 78.");
        Assert.Equal(2, links.Count);
        Assert.Equal("mailto:ada@example.org", links[0].Target);
        Assert.Equal("tel:+33612345678", links[1].Target);
    }

    [Fact]
    public void ShortNumbersAndYearsAreNoPhones() =>
        Assert.Empty(LinkDetector.Find("In 2026 we had 12 rooms and 300 specs."));

    [Fact]
    public void MarkersStyleWholeWords()
    {
        var spans = MessageMarkup.Parse("a *bold* and _italic_ ~gone~ `x*y*`", [], false);
        Assert.Contains(spans, s => s.Text == "bold" && s.Style == TextStyle.Bold);
        Assert.Contains(spans, s => s.Text == "italic" && s.Style == TextStyle.Italic);
        Assert.Contains(spans, s => s.Text == "gone" && s.Style == TextStyle.Strike);
        Assert.Contains(spans, s => s.Text == "x*y*" && s.Style == TextStyle.Code);
    }

    [Fact]
    public void MarkersInsideWordsAndLinksStayAsWritten()
    {
        var spans = MessageMarkup.Parse("snake_case_name and https://a.example/x_y_z", [], false);
        Assert.Equal("snake_case_name and ", spans[0].Text);
        Assert.Equal(TextStyle.None, spans[0].Style);
        Assert.Equal("https://a.example/x_y_z", spans[1].Link);
    }

    [Fact]
    public void StylesNest()
    {
        var spans = MessageMarkup.Parse("*_both_*", [], false);
        var span = Assert.Single(spans);
        Assert.Equal(TextStyle.Bold | TextStyle.Italic, span.Style);
    }

    [Fact]
    public void MentionsOpenTheirMember()
    {
        var spans = MessageMarkup.Parse("hi @Grace Hopper, and @all", [new MentionName("dev-g", "Grace Hopper")], true);
        Assert.Contains(spans, s => s.Text == "@Grace Hopper" && s.MentionId == "dev-g");
        Assert.Contains(spans, s => s.Text == "@all" && s.MentionId == MessageMarkup.Everyone);
    }

    [Fact]
    public void AnUnclosedMarkerIsText()
    {
        var span = Assert.Single(MessageMarkup.Parse("5 * 3 = 15", [], false));
        Assert.Equal("5 * 3 = 15", span.Text);
    }
}
