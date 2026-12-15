using System.Globalization;
using Microsoft.UI.Xaml;

namespace Buccanet.Windows.Features.Shell;

/// <summary>
/// Choices read from the environment at launch, for the UI tests and for trying the app in another theme or
/// language: BUCCANET_THEME (Light or Dark) and BUCCANET_LANGUAGE (en-US or fr-FR) override the system's.
/// BUCCANET_VOICE_INPUT names a sound file that voice messages record from in place of the microphone, and
/// BUCCANET_HELLO (verified, failed or canceled) answers in place of Windows Hello, for machines that have neither.
/// Without them the app follows the system. BUCCANET_DATA, read by the store, names the local state folder.
/// </summary>
public static class LaunchOptions
{
    public static ApplicationTheme? Theme => Read("BUCCANET_THEME") switch
    {
        "Light" => ApplicationTheme.Light,
        "Dark" => ApplicationTheme.Dark,
        _ => null,
    };

    public static string? VoiceInput => Read("BUCCANET_VOICE_INPUT");

    public static string? HelloAnswer => Read("BUCCANET_HELLO");

    /// <summary>A walk measuring how smooth the window stays asks the app to trace the gaps between its frames.</summary>
    public static bool WatchFrames => Read("BUCCANET_WATCH_FRAMES") == "1";

    /// <summary>Applies the language choice to the string catalogue and the regional formats, before any string loads.</summary>
    public static void ApplyLanguage()
    {
        if (Read("BUCCANET_LANGUAGE") is not { } language) return;
        Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = language;
        var culture = CultureInfo.GetCultureInfo(language);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    private static string? Read(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
