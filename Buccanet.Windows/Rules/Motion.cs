namespace Buccanet.Windows.Rules;

/// <summary>
/// The app's motion: short movements that say what changed, each removed when the person asked Windows for fewer
/// animations, so the change then happens at once.
/// </summary>
public static class Motion
{
    /// <summary>A reaction pill growing in or shrinking out.</summary>
    public static readonly TimeSpan Pill = TimeSpan.FromMilliseconds(180);

    /// <summary>The size a pill grows from and shrinks to.</summary>
    public const float PillFrom = 0.85f;

    /// <summary>The viewer growing in over the window.</summary>
    public static readonly TimeSpan Viewer = TimeSpan.FromMilliseconds(200);

    /// <summary>The highlight on a message a jump landed on, fading out.</summary>
    public static readonly TimeSpan Highlight = TimeSpan.FromMilliseconds(1500);

    /// <summary>A message let go after a swipe, coming back to its place.</summary>
    public static readonly TimeSpan SwipeBack = TimeSpan.FromMilliseconds(250);

    /// <summary>Whether to move at all, so a view can skip setting up an animation that would last no time.</summary>
    public static bool Moves(bool reduced) => !reduced;
}
