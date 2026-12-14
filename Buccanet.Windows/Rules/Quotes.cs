using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

/// <summary>
/// How a quoted message is named: its author, "You" for the person's own as in their bubbles, then the room it was
/// written in when a private reply brought it from another room.
/// </summary>
public static class Quotes
{
    public static string Author(Quote quote, string you) => quote.Own ? you : quote.AuthorName;

    public static string Heading(Quote quote, string you) =>
        quote.Origin?.RoomTitle is { Length: > 0 } room ? $"{Author(quote, you)} · {room}" : Author(quote, you);

    /// <summary>Whether pressing the quote leads somewhere: to its message here, or to the room it came from.</summary>
    public static bool Leads(Quote quote) => !quote.Deleted && (quote.Available || quote.Origin is not null);
}
