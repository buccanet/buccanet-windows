using System.Net;
using System.Text.RegularExpressions;

namespace Buccanet.Windows.Rules;

/// <summary>What a page says about itself: its title, description and image, from Open Graph or the title tag.</summary>
public sealed record PageSummary(string? Title, string? Description, string? Image);

/// <summary>Reads the head of a web page for a link preview, and finds the link a text would preview.</summary>
public static partial class LinkPreviews
{
    private const int TitleLength = 120;
    private const int DescriptionLength = 240;

    [GeneratedRegex("<meta\\s+[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MetaTag();

    [GeneratedRegex("(property|name|content)\\s*=\\s*(\"([^\"]*)\"|'([^']*)')", RegexOptions.IgnoreCase)]
    private static partial Regex Attribute();

    [GeneratedRegex("<title[^>]*>([^<]*)</title>", RegexOptions.IgnoreCase)]
    private static partial Regex TitleTag();

    /// <summary>The first web link of a text, the one a preview shows.</summary>
    public static string? FirstLink(string text) =>
        LinkDetector.Find(text).FirstOrDefault(link => link.Kind == LinkKind.Web) is { Length: > 0 } link ? link.Target : null;

    public static PageSummary Read(string html, Uri page)
    {
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match tag in MetaTag().Matches(html))
        {
            string? key = null;
            string? content = null;
            foreach (Match attribute in Attribute().Matches(tag.Value))
            {
                var value = attribute.Groups[3].Success ? attribute.Groups[3].Value : attribute.Groups[4].Value;
                if (attribute.Groups[1].Value.Equals("content", StringComparison.OrdinalIgnoreCase)) content = value;
                else key = value;
            }
            if (key is not null && content is not null) meta.TryAdd(key, content);
        }
        var title = Pick(meta, "og:title", "twitter:title") ?? (TitleTag().Match(html) is { Success: true } found ? found.Groups[1].Value : null);
        var description = Pick(meta, "og:description", "twitter:description", "description");
        var image = Pick(meta, "og:image", "twitter:image");
        return new PageSummary(Clean(title, TitleLength), Clean(description, DescriptionLength), Absolute(image, page));
    }

    private static string? Pick(Dictionary<string, string> meta, params string[] keys) =>
        keys.Select(key => meta.GetValueOrDefault(key)).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private static string? Clean(string? text, int length)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var plain = RoomListPreview.OneLine(WebUtility.HtmlDecode(text));
        return plain.Length <= length ? plain : plain[..length].TrimEnd() + "…";
    }

    private static string? Absolute(string? image, Uri page) =>
        image is not null && Uri.TryCreate(page, WebUtility.HtmlDecode(image), out var uri) && uri.Scheme is "https" or "http" ? uri.ToString() : null;
}
