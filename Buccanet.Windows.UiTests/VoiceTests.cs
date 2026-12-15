using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Voice messages on screen, recorded from a sound file the app reads in place of the runner's missing microphone:
/// recording hands free with its timer and live waveform, pause and resume, the preview kept as the room's draft,
/// sending, playing with its progress, seeking and speed, voice messages playing in a row, the small player outside
/// the room, and holding the button to slide away or lock.
/// </summary>
public sealed class VoiceTests
{
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Still = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task VoiceMessages()
    {
        using var scene = await Scene.StartAsync("vo-", data => new Dictionary<string, string> { ["BUCCANET_VOICE_INPUT"] = TestFiles.Voice(data) });
        var app = scene.App;
        Steps.CreateGroup(app, "Other room");
        app.Select("room", IsRoom);
        app.WaitNamed("room-title", Steps.Room);
        Recording(app);
        DraftKept(app);
        if (SendAndPlay(app)) InARow(app);
        Gestures(app);
    }

    private static bool IsRoom(AutomationElement e) => AppRun.NameOf(e).Contains(Steps.Room);

    private static string Timer(AppRun app) => AppRun.NameOf(app.Find("voice-timer"));

    /// <summary>Recording starts at once, its timer runs and the waveform moves; paused, the timer holds; resumed, it runs.</summary>
    private static void Recording(AppRun app)
    {
        app.Click("voice");
        app.Find("VoiceStop");
        var bars = app.Pixels("voice-waveform");
        TimerRuns(app);
        Assert.True(Retry.WhileFalse(() => app.Pixels("voice-waveform") != bars, Settle, TimeSpan.FromMilliseconds(200)).Result, "The waveform did not move.");
        app.Shot("01-recording");
        app.Click("VoicePauseRecording");
        var paused = Timer(app);
        Thread.Sleep(1500);
        Assert.Equal(paused, Timer(app));
        app.Shot("02-paused");
        app.Click("VoiceResume");
        Assert.True(Retry.WhileFalse(() => Timer(app) != paused, Settle, TimeSpan.FromMilliseconds(200)).Result, "The timer did not run again.");
        Thread.Sleep(1500);
        app.Click("VoiceStop");
        app.Find("VoiceListen");
        app.Shot("03-preview");
    }

    /// <summary>Leaving the room keeps the preview as its draft, named in the list; back in the room, it is there to send.</summary>
    private static void DraftKept(AppRun app)
    {
        app.Select("room", e => AppRun.NameOf(e).Contains("Other room"));
        app.WaitNamed("room-preview", "Voice message");
        app.Shot("04-voice-draft");
        app.Select("room", IsRoom);
        app.Find("VoiceListen");
    }

    /// <summary>
    /// Sent, the message shows as a voice bubble; played, its position moves, and seeking and speed follow. A device
    /// without an audio output says it cannot play it, which outcomes.txt then records; false then.
    /// </summary>
    private static bool SendAndPlay(AppRun app)
    {
        app.Click("SendButtonName");
        app.Find("voice-play");
        app.Shot("04b-voice-bubble");
        app.Gone("room-preview", e => AppRun.NameOf(e).Contains("Voice message 0"));
        app.Click("voice-play");
        var position = app.Find("voice-position");
        var moved = Retry.WhileFalse(() => position.Patterns.RangeValue.Pattern.Value.Value > 0, Settle, TimeSpan.FromMilliseconds(200)).Result;
        if (!moved && app.TryWait("notice", e => e.FindAllDescendants().Any(d => AppRun.NameOf(d).Contains("can’t play")), TimeSpan.FromSeconds(2)) is not null)
        {
            app.Shot("05-cannot-play");
            AppRun.Note("voice: the runner has no audio output, so the voice message could not play; the app said so");
            return false;
        }
        Assert.True(moved, "Playback did not move.");
        app.Shot("05-playing");
        app.Click("voice-speed");
        app.WaitNamed("voice-speed", "1.5");
        position.Patterns.RangeValue.Pattern.SetValue(0.5);
        Assert.InRange(position.Patterns.RangeValue.Pattern.Value.Value, 0.45, 1);
        app.Shot("06-speed-and-seek");
        return true;
    }

    /// <summary>A second voice message plays once the first ends; heard from another room, the small player shows.</summary>
    private static void InARow(AppRun app)
    {
        app.Click("voice");
        app.Find("VoiceStop");
        Thread.Sleep(2000);
        app.Click("SendButtonName");
        Assert.True(Retry.WhileFalse(() => app.Window.FindAllDescendants(cf => cf.ByAutomationId("voice-play")).Length >= 2, Settle, TimeSpan.FromMilliseconds(200)).Result);
        var plays = app.Window.FindAllDescendants(cf => cf.ByAutomationId("voice-play"));
        plays[0].Patterns.Invoke.Pattern.Invoke();
        app.Select("room", e => AppRun.NameOf(e).Contains("Other room"));
        app.Find("mini-player-stop");
        app.Shot("07-mini-player");
        app.Select("room", IsRoom);
        Assert.True(Retry.WhileFalse(
            () => AppRun.NameOf(app.Window.FindAllDescendants(cf => cf.ByAutomationId("voice-play"))[1]).Contains("Pause"),
            TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(200)).Result, "The second voice message did not play next.");
        app.Shot("08-next-plays");
    }

    /// <summary>
    /// Held with the mouse for two seconds without moving, the recording runs and the button keeps the pointer; let go,
    /// it is sent. Held under a finger and slid left, it goes; slid up, it locks and keeps recording once let go, also
    /// when the finger then goes left.
    /// </summary>
    private static void Gestures(AppRun app)
    {
        // The mouse and the finger work on the screen: the window fills it again, whatever moved it since the walk began.
        app.Maximize();
        var button = app.Find("voice").BoundingRectangle.Center();
        MouseHeld(app, button);
        var sent = Plays(app);
        Touch.Slide(button, button with { X = button.X - 180 }, Still);
        app.Gone("voice-timer");
        Thread.Sleep(1000);
        Assert.Equal(sent, Plays(app));
        app.Shot("09-slid-away");
        Touch.Slide(button, button with { Y = button.Y - 100 }, Still);
        Thread.Sleep(1000);
        app.Find("VoiceStop");
        TimerRuns(app);
        app.Shot("10-locked");
        app.Click("VoiceDelete");
        app.Gone("voice-timer");
        LockedThenSlidLeft(app, button);
    }

    /// <summary>Locked once the finger went up, the recording stays when the finger then goes left past the cancel distance.</summary>
    private static void LockedThenSlidLeft(AppRun app, System.Drawing.Point button)
    {
        var up = button with { Y = button.Y - 100 };
        Touch.Along(Still, button, up, up with { X = up.X - 180 });
        Thread.Sleep(1000);
        app.Find("VoiceStop");
        TimerRuns(app);
        app.Shot("11-locked-wins");
        app.Click("VoiceDelete");
        app.Gone("voice-timer");
    }

    /// <summary>The pointer held still on the microphone keeps it: the trace shows no capture lost, and the timer runs.</summary>
    private static void MouseHeld(AppRun app, System.Drawing.Point button)
    {
        var before = Plays(app);
        Mouse.MoveTo(button);
        var from = app.TraceLines().Length;
        Mouse.Down(MouseButton.Left);
        app.Find("voice-timer");
        Thread.Sleep(2000);
        var held = app.TraceLines().Skip(from).ToList();
        Assert.Contains(held, line => line.Contains("voice button: pressed by Mouse"));
        Assert.DoesNotContain(held, line => line.Contains("capture lost"));
        TimerRuns(app);
        Mouse.Up(MouseButton.Left);
        app.Gone("voice-timer");
        Assert.True(Retry.WhileFalse(() => Plays(app) == before + 1, Settle, TimeSpan.FromMilliseconds(200)).Result, "Letting go did not send.");
    }

    private static void TimerRuns(AppRun app)
    {
        var first = Timer(app);
        Assert.True(Retry.WhileFalse(() => Timer(app) != first, Settle, TimeSpan.FromMilliseconds(200)).Result, "The recording stopped.");
    }

    private static int Plays(AppRun app) => app.Window.FindAllDescendants(cf => cf.ByAutomationId("voice-play")).Length;
}
