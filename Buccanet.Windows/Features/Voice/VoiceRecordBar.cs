using System.Runtime.InteropServices.WindowsRuntime;
using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace Buccanet.Windows.Features.Voice;

/// <summary>
/// The bar that replaces the field while recording: a timer and a live waveform. Sliding left cancels, sliding up
/// locks; locked, the person pauses, resumes and stops to listen before sending.
/// </summary>
public sealed partial class VoiceRecordBar : Grid
{
    private const double CancelDistance = 120;
    private const double LockDistance = 60;
    private const int LiveBars = 48;
    private readonly WaveformView _waveform = new();
    private readonly TextBlock _timer = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 48 };
    private readonly TextBlock _hint = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
    private readonly DispatcherQueueTimer _tick;
    private readonly MediaPlayer _preview = new();
    private VoiceRecorder? _recorder;
    private AttachmentDraft? _recorded;
    private bool _locked;
    private VoiceState _state = VoiceState.Idle;

    public VoiceRecordBar()
    {
        ColumnSpacing = 12;
        foreach (var width in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_timer, "voice-timer");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_waveform, "voice-waveform");
        SetColumn(_timer, 1);
        SetColumn(_waveform, 2);
        SetColumn(_actions, 3);
        Children.Add(_hint);
        Children.Add(_timer);
        Children.Add(_waveform);
        Children.Add(_actions);
        _tick = DispatcherQueue.CreateTimer();
        _tick.Interval = TimeSpan.FromMilliseconds(200);
        _tick.Tick += (_, _) => Tick();
    }

    /// <summary>Five times a second: the timer, and the loudness measured since, drawn as the live waveform.</summary>
    private void Tick()
    {
        if (_recorder is not { } recorder) return;
        _timer.Text = TimeLabels.Duration(recorder.Elapsed);
        _waveform.Push(recorder.TakeLevels().Select(level => (byte)(level * 255)).ToArray(), LiveBars);
    }

    /// <summary>A recording to send, with the message it answers when the person was replying.</summary>
    public event Action<AttachmentDraft>? Send;

    public event Action<string>? Failed;

    /// <summary>Recording started (true) or stopped, sent or cancelled (false).</summary>
    public event Action<bool>? RecordingChanged;

    /// <summary>Recording stopped into a preview, by the person or by an interruption: the room keeps it as a draft.</summary>
    public event Action<AttachmentDraft>? Previewed;

    /// <summary>The person deleted the recording, so a draft kept for the room goes too.</summary>
    public event Action? Discarded;

    public bool Active => _recorder is not null || _recorded is not null;

    public async Task StartAsync(bool locked)
    {
        if (Active) return;
        _locked = locked;
        _recorder = new VoiceRecorder();
        _recorder.Interrupted += () => DispatcherQueue.TryEnqueue(async () => await OnInterruptedAsync());
        try
        {
            await _recorder.StartAsync();
            _state = locked ? VoiceState.Locked : VoiceState.Holding;
            Visibility = Visibility.Visible;
            _waveform.Show([]);
            ShowControls();
            _tick.Start();
            RecordingChanged?.Invoke(true);
        }
        catch (Exception error)
        {
            Core.ErrorLog.Write(error);
            _recorder = null;
            Close();
            Failed?.Invoke(Strings.Get("MicrophoneDenied"));
        }
    }

    /// <summary>Follows the finger or the pointer while held: left far enough cancels, up far enough locks.</summary>
    public void Slide(double dx, double dy)
    {
        if (_locked || _recorder is null) return;
        if (dx < -CancelDistance)
        {
            Cancel();
            return;
        }
        if (dy < -LockDistance) Lock();
    }

    /// <summary>Keeps recording hands free, with the controls to pause, stop, delete or send.</summary>
    public void Lock()
    {
        if (_locked || _recorder is null) return;
        _locked = true;
        _state = VoiceState.Locked;
        ShowControls();
    }

    /// <summary>Letting go sends the recording, unless it was locked for hands free recording.</summary>
    public async Task ReleaseAsync()
    {
        if (_locked || _recorder is null) return;
        await FinishAndSendAsync();
    }

    /// <summary>The person deletes the recording: it goes, and so does the room's voice draft.</summary>
    public void Cancel()
    {
        _ = AbandonAsync();
        Discarded?.Invoke();
    }

    private async Task AbandonAsync()
    {
        _tick.Stop();
        var recorder = _recorder;
        _recorder = null;
        _recorded = null;
        _preview.Source = null;
        Close();
        if (recorder is not null) await recorder.CancelAsync();
    }

    private async Task FinishAndSendAsync()
    {
        var draft = await StopAsync();
        Close();
        if (draft is not null) Send?.Invoke(draft);
    }

    private async Task<AttachmentDraft?> StopAsync()
    {
        _tick.Stop();
        var recorder = _recorder;
        _recorder = null;
        return recorder is null ? _recorded : await recorder.FinishAsync();
    }

    private void Close()
    {
        _state = VoiceState.Idle;
        RecordingChanged?.Invoke(false);
        _recorded = null;
        Visibility = Visibility.Collapsed;
    }

    private void ShowControls()
    {
        _actions.Children.Clear();
        _hint.Text = _locked ? "" : Strings.Get("VoiceSlideHint");
        if (!_locked) return;
        _actions.Children.Add(Command(Glyphs.Delete, "VoiceDelete", Cancel));
        if (_recorder is not null)
        {
            _actions.Children.Add(Command(_recorder.Paused ? Glyphs.Microphone : Glyphs.Pause, _recorder.Paused ? "VoiceResume" : "VoicePauseRecording", async () => await TogglePauseAsync()));
            _actions.Children.Add(Command(Glyphs.Stop, "VoiceStop", async () => await PreviewAsync()));
        }
        else if (_recorded is not null)
        {
            _actions.Children.Add(Command(Glyphs.Play, "VoiceListen", TogglePreview));
        }
        var send = Command(Glyphs.Send, "SendButtonName", async () => await FinishAndSendAsync());
        send.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        _actions.Children.Add(send);
    }

    private async Task TogglePauseAsync()
    {
        if (_recorder is null) return;
        if (_recorder.Paused) await _recorder.ResumeAsync();
        else await _recorder.PauseAsync();
        _state = _recorder.Paused ? VoiceState.Paused : VoiceState.Locked;
        ShowControls();
    }

    /// <summary>Stops recording and lets the person listen before sending.</summary>
    private async Task PreviewAsync()
    {
        _recorded = await StopAsync();
        if (_recorded is null) return;
        RecordingChanged?.Invoke(false);
        Previewed?.Invoke(_recorded);
        await ShowDraftAsync(_recorded);
    }

    /// <summary>
    /// The microphone went away, another app took it or a limit was reached: recording stops into a preview, keeping
    /// what was recorded, and the person reads why.
    /// </summary>
    private async Task OnInterruptedAsync()
    {
        if (_recorder is null || VoiceStates.OnInterrupted(_state) != VoiceState.Preview) return;
        _locked = true;
        await PreviewAsync();
        Failed?.Invoke(Strings.Get("VoiceInterrupted"));
    }

    /// <summary>Takes what was recorded, to keep as the room's draft when the person leaves the room; null when nothing was.</summary>
    public async Task<AttachmentDraft?> KeepAsync()
    {
        if (!VoiceStates.KeepsDraftOnLeaving(_state)) return null;
        var kept = await StopAsync();
        _preview.Source = null;
        Close();
        return kept;
    }

    /// <summary>Shows a voice draft kept for the room, ready to listen to, send or delete.</summary>
    public async Task ShowDraftAsync(AttachmentDraft draft)
    {
        _recorded = draft;
        _locked = true;
        _state = VoiceState.Preview;
        Visibility = Visibility.Visible;
        _waveform.Show(draft.Waveform, LiveBars);
        _timer.Text = TimeLabels.Duration(TimeSpan.FromMilliseconds(draft.DurationMs ?? 0));
        var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(draft.Bytes.AsBuffer());
        stream.Seek(0);
        _preview.Source = MediaSource.CreateFromStream(stream, draft.Mime);
        ShowControls();
    }

    private void TogglePreview()
    {
        if (_preview.PlaybackSession.PlaybackState == MediaPlaybackState.Playing) _preview.Pause();
        else _preview.Play();
    }

    private static Button Command(string glyph, string key, Action action)
    {
        var button = new Button { Content = Optics.Icon(glyph, 16), Style = (Style)Application.Current.Resources["IconButtonStyle"] };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, key);
        ToolTipService.SetToolTip(button, Strings.Get(key));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, Strings.Get(key));
        button.Click += (_, _) => action();
        return button;
    }
}
