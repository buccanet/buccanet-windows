namespace Buccanet.Windows.Rules;

/// <summary>
/// The colour of an author's name in groups, drawn from the person's id (or the device's before the card arrives),
/// so it stays the same as members come and go. Each entry has a light and a dark value readable on bubbles.
/// </summary>
public static class AuthorColors
{
    public static readonly (string Light, string Dark)[] Palette =
    [
        ("#7A3E9D", "#D7A6F2"),
        ("#1F6FBF", "#7EB8F2"),
        ("#2E7D32", "#8ED18F"),
        ("#B5530F", "#F2A86B"),
        ("#AD1457", "#F48FB1"),
        ("#00796B", "#6FD3C4"),
        ("#5D4BB8", "#B3A6F2"),
        ("#8A6D00", "#E8CB5C"),
    ];

    /// <summary>A stable index in the palette, from FNV-1a over the id's UTF-16 units.</summary>
    public static int Index(string id)
    {
        var hash = 2166136261u;
        foreach (var unit in id)
        {
            hash ^= unit;
            hash *= 16777619u;
        }
        return (int)(hash % (uint)Palette.Length);
    }
}
