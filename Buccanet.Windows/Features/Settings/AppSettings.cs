using System.Text.Json;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;

namespace Buccanet.Windows.Features.Settings;

/// <summary>
/// What this device keeps to itself: whether it fetches link previews, the emoji the person uses, and the app's
/// appearance, light, dark or the system's.
/// </summary>
public sealed record LocalChoices(bool LinkPreviews, List<EmojiUse> Emoji, ElementTheme Theme = ElementTheme.Default)
{
    public static readonly LocalChoices Initial = new(false, []);
}

/// <summary>The device's own choices, saved as JSON in the app's local state folder.</summary>
public static class AppSettings
{
    private static string? _path;

    public static LocalChoices Current { get; private set; } = LocalChoices.Initial;

    public static void Load(string directory)
    {
        _path = Path.Combine(directory, "settings.json");
        if (!File.Exists(_path)) return;
        try
        {
            Current = JsonSerializer.Deserialize<LocalChoices>(File.ReadAllText(_path)) ?? LocalChoices.Initial;
        }
        catch (JsonException)
        {
            Current = LocalChoices.Initial;
        }
    }

    public static void Save(LocalChoices choices)
    {
        Current = choices;
        if (_path is not null) File.WriteAllText(_path, JsonSerializer.Serialize(choices));
    }

    /// <summary>Counts one use of an emoji for the recent emoji of the picker.</summary>
    public static void UsedEmoji(string emoji) => Save(Current with { Emoji = EmojiRecents.Used(Current.Emoji, emoji, DateTime.Now) });

    public static List<string> RecentEmoji() => EmojiRecents.Ranked(Current.Emoji, DateTime.Now);
}
