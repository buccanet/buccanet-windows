using Windows.UI.ViewManagement;

namespace Buccanet.Windows.Design;

/// <summary>What the person asked Windows for: fewer animations, and high contrast colours.</summary>
public static class SystemPreferences
{
    private static readonly UISettings Interface = new();
    private static readonly AccessibilitySettings Accessibility = new();

    public static bool ReducedMotion => !Interface.AnimationsEnabled;

    public static bool HighContrast => Accessibility.HighContrast;
}
