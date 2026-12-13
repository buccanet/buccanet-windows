namespace Buccanet.Windows.Rules;

/// <summary>Where a voice message stands while the person makes it.</summary>
public enum VoiceState
{
    Idle,
    Holding,
    Locked,
    Paused,
    Preview,
}

/// <summary>
/// What happens to a voice message when something outside the app intervenes, or the person leaves the room: what
/// was recorded is kept, as a preview to listen to or as the room's draft.
/// </summary>
public static class VoiceStates
{
    /// <summary>The microphone went away, another app took it, or a limit was reached: recording stops into a preview.</summary>
    public static VoiceState OnInterrupted(VoiceState state) => state is VoiceState.Holding or VoiceState.Locked or VoiceState.Paused ? VoiceState.Preview : state;

    /// <summary>Leaving the room keeps whatever was recorded as the room's draft.</summary>
    public static bool KeepsDraftOnLeaving(VoiceState state) => state is not VoiceState.Idle;
}
