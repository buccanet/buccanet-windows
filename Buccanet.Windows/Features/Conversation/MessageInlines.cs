using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Text;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// Writes a message's text into a rich text block: styles, links, emails and phones as links, mentions as links that
/// open the member, and room at the end of the last line for the time and ticks.
/// </summary>
public static class MessageInlines
{
    private static readonly FontFamily Code = new("Cascadia Mono, Consolas");

    public static void Fill(RichTextBlock block, IReadOnlyList<TextSpan> spans, double metaWidth, Action<string> openMember)
    {
        block.Blocks.Clear();
        var paragraph = new Paragraph();
        foreach (var span in spans) paragraph.Inlines.Add(Inline(span, openMember));
        if (metaWidth > 0) paragraph.Inlines.Add(new InlineUIContainer { Child = new Border { Width = metaWidth, Height = 1 } });
        block.Blocks.Add(paragraph);
    }

    public static IReadOnlyList<TextSpan> Spans(ChatMessage message, RoomInfo? room)
    {
        var members = room?.Members ?? [];
        var mentioned = members
            .Where(member => message.Mentions.Contains(member.DeviceId))
            .Select(member => new MentionName(member.DeviceId, member.Name))
            .ToList();
        return MessageMarkup.Parse(message.Text, mentioned, message.MentionsAll);
    }

    private static Inline Inline(TextSpan span, Action<string> openMember)
    {
        var run = Styled(new Run { Text = span.Text }, span.Style);
        if (span.MentionId is { } member)
        {
            var mention = new Hyperlink { UnderlineStyle = UnderlineStyle.None, FontWeight = FontWeights.SemiBold };
            mention.Inlines.Add(run);
            if (member != MessageMarkup.Everyone) mention.Click += (_, _) => openMember(member);
            return mention;
        }
        if (span.Link is { } target && Uri.TryCreate(target, UriKind.Absolute, out var uri))
        {
            var link = new Hyperlink { NavigateUri = uri };
            link.Inlines.Add(run);
            return link;
        }
        return run;
    }

    private static Run Styled(Run run, TextStyle style)
    {
        if (style.HasFlag(TextStyle.Bold)) run.FontWeight = FontWeights.Bold;
        if (style.HasFlag(TextStyle.Italic)) run.FontStyle = FontStyle.Italic;
        if (style.HasFlag(TextStyle.Strike)) run.TextDecorations = TextDecorations.Strikethrough;
        if (style.HasFlag(TextStyle.Code)) run.FontFamily = Code;
        return run;
    }
}
