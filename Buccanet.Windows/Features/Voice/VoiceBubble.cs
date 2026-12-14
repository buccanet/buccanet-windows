using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Voice;

/// <summary>
/// A voice message in a bubble: play and pause, a waveform that fills as it plays with a draggable position, the
/// length, and the speed.
/// </summary>
public sealed partial class VoiceBubble : Grid
{
    private const int Bars = 40;
    private readonly ChatMessage _message;
    private readonly AttachmentView _voice;
    private readonly Func<IEnumerable<(ChatMessage, AttachmentView)>> _following;
    private readonly Button _play = new() { Style = (Style)Application.Current.Resources["IconButtonStyle"] };
    private readonly WaveformView _waveform = new();
    private readonly Slider _position = new() { Minimum = 0, Maximum = 1, StepFrequency = 0.01, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _time = new() { Style = (Style)Application.Current.Resources["MetaTextStyle"] };
    private readonly Button _speed = new() { Style = (Style)Application.Current.Resources["IconButtonStyle"], Padding = new Thickness(6, 2, 6, 2), MinWidth = 40 };
    private bool _updating;

    public VoiceBubble(ChatMessage message, AttachmentView voice, Func<IEnumerable<(ChatMessage, AttachmentView)>> following)
    {
        _message = message;
        _voice = voice;
        _following = following;
        ColumnSpacing = 8;
        MinWidth = 260;
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
        RowDefinitions.Add(new RowDefinition());
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Build();
        Loaded += (_, _) => VoicePlayer.Shared.Changed += Show;
        Unloaded += (_, _) => VoicePlayer.Shared.Changed -= Show;
        Show();
    }

    private void Build()
    {
        _play.Click += async (_, _) => await Toggle();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_play, "voice-play");
        _speed.Click += (_, _) => VoicePlayer.Shared.NextSpeed();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_speed, "voice-speed");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_position, "voice-position");
        ToolTipService.SetToolTip(_speed, Strings.Get("VoiceSpeed"));
        _waveform.Show(_voice.Waveform, Bars);
        TransparentTrack(_position);
        _position.ValueChanged += (_, e) =>
        {
            if (!_updating && VoicePlayer.Shared.IsCurrent(_voice)) VoicePlayer.Shared.Seek(e.NewValue);
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_position, Strings.Get("VoicePosition"));
        var track = new Grid { Children = { _waveform, _position } };
        SetColumn(track, 1);
        SetColumn(_speed, 2);
        SetRow(_time, 1);
        SetColumn(_time, 1);
        Children.Add(_play);
        Children.Add(track);
        Children.Add(_speed);
        Children.Add(_time);
        // The person's own voice message is on this device from the start, so it plays while it uploads.
        _play.IsEnabled = _voice.State == TransferState.Ready || (_message.Own && _voice.State == TransferState.Uploading);
    }

    /// <summary>The slider keeps its thumb and keyboard steps while the waveform under it shows the track.</summary>
    private static void TransparentTrack(Slider slider)
    {
        foreach (var key in new[] { "SliderTrackFill", "SliderTrackFillPointerOver", "SliderTrackFillPressed", "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed" })
        {
            slider.Resources[key] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        }
    }

    private async Task Toggle()
    {
        var player = VoicePlayer.Shared;
        if (player.IsCurrent(_voice) && player.Playing)
        {
            player.Pause();
            return;
        }
        await player.PlayAsync(_message, _voice, _following());
    }

    private void Show()
    {
        var player = VoicePlayer.Shared;
        var current = player.IsCurrent(_voice);
        var length = TimeSpan.FromMilliseconds(_voice.DurationMs ?? 0);
        var played = current && player.Length > TimeSpan.Zero ? player.Position / player.Length : 0;
        _play.Content = Optics.Icon(current && player.Playing ? Glyphs.Pause : Glyphs.Play, 16);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_play, Strings.Get(current && player.Playing ? "VoicePause" : "VoicePlay"));
        _waveform.Paint(played);
        _updating = true;
        _position.Value = played;
        _updating = false;
        _time.Text = TimeLabels.Duration(current ? player.Position : length);
        _speed.Content = Strings.Format("VoiceSpeedLabel", (current ? player.Speed : 1).ToString("0.#", Strings.Culture));
    }
}
