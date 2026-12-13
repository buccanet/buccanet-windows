using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

/// <summary>How a quoted message names its author: "You" for the person's own, as in their bubbles.</summary>
public static class Quotes
{
    public static string Author(Quote quote, string you) => quote.Own ? you : quote.AuthorName;
}
