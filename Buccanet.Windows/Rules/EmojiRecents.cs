namespace Buccanet.Windows.Rules;

/// <summary>An emoji the person used: how many times and when last.</summary>
public sealed record EmojiUse(string Emoji, int Count, DateTime LastUsed);

/// <summary>
/// Recently and often used emoji first: each use counts, and its weight halves every week, so a favourite stays
/// near the front while a passing choice fades. The emoji are kept as chosen, skin tone included.
/// </summary>
public static class EmojiRecents
{
    public const int Shown = 24;
    private static readonly TimeSpan HalfLife = TimeSpan.FromDays(7);

    public static double Score(EmojiUse use, DateTime now) =>
        use.Count * Math.Pow(0.5, Math.Max(0, (now - use.LastUsed).TotalDays) / HalfLife.TotalDays);

    public static List<string> Ranked(IEnumerable<EmojiUse> uses, DateTime now) =>
        uses.OrderByDescending(use => Score(use, now)).ThenByDescending(use => use.LastUsed).Take(Shown).Select(use => use.Emoji).ToList();

    public static List<EmojiUse> Used(IReadOnlyList<EmojiUse> uses, string emoji, DateTime now)
    {
        var known = uses.FirstOrDefault(use => use.Emoji == emoji);
        var others = uses.Where(use => use.Emoji != emoji);
        return [.. others, new EmojiUse(emoji, (known?.Count ?? 0) + 1, now)];
    }
}
