using System.Runtime.InteropServices.WindowsRuntime;
using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Microsoft.UI.Dispatching;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace Buccanet.Windows.Features.Voice;

/// <summary>
/// The one voice player of the app: it keeps playing outside the room, at 1x, 1.5x or 2x, from any position, and
/// moves on to the next voice message of the room when one ends.
/// </summary>
public sealed class VoicePlayer
{
    public static readonly double[] Speeds = [1, 1.5, 2];
    private readonly MediaPlayer _player = new();
    private DispatcherQueue? _ui;
    private Session? _session;
    private List<(ChatMessage Message, AttachmentView Voice)> _queue = new();

    private VoicePlayer()
    {
        _player.MediaEnded += (_, _) => OnUi(PlayNext);
        _player.PlaybackSession.PositionChanged += (_, _) => OnUi(() => Changed?.Invoke());
        _player.PlaybackSession.PlaybackStateChanged += (_, _) => OnUi(() => Changed?.Invoke());
        _player.MediaFailed += (_, args) =>
        {
            ErrorLog.Write(new InvalidOperationException($"voice playback: {args.Error} {args.ErrorMessage}", args.ExtendedErrorCode));
            OnUi(() => Failed?.Invoke());
        };
    }

    /// <summary>A voice message could not play on this device, as one without an audio output; on the UI thread.</summary>
    public event Action? Failed;

    public static VoicePlayer Shared { get; } = new();

    public ChatMessage? Message { get; private set; }

    public AttachmentView? Voice { get; private set; }

    public double Speed { get; private set; } = 1;

    public bool Playing => _player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing;

    public TimeSpan Position => _player.PlaybackSession.Position;

    public TimeSpan Length => Voice?.DurationMs is { } ms ? TimeSpan.FromMilliseconds(ms) : _player.PlaybackSession.NaturalDuration;

    /// <summary>Raised on the UI thread when the position, the state or the message playing changes.</summary>
    public event Action? Changed;

    public void Attach(Session session, DispatcherQueue ui)
    {
        _session = session;
        _ui = ui;
    }

    public bool IsCurrent(AttachmentView voice) => Voice?.Id == voice.Id;

    /// <summary>Plays a voice message, then the voice messages after it in <paramref name="following"/>.</summary>
    public async Task PlayAsync(ChatMessage message, AttachmentView voice, IEnumerable<(ChatMessage, AttachmentView)> following)
    {
        if (IsCurrent(voice))
        {
            _player.Play();
            return;
        }
        _queue = following.ToList();
        await LoadAsync(message, voice);
    }

    private async Task LoadAsync(ChatMessage message, AttachmentView voice)
    {
        if (_session is null || await _session.Client.Media(voice.Id) is not { } bytes) return;
        var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(bytes.AsBuffer());
        stream.Seek(0);
        Message = message;
        Voice = voice;
        _player.Source = MediaSource.CreateFromStream(stream, voice.Mime);
        _player.PlaybackSession.PlaybackRate = Speed;
        _player.Play();
        Changed?.Invoke();
    }

    public void Pause() => _player.Pause();

    public void Seek(double fraction)
    {
        var length = Length;
        if (length > TimeSpan.Zero) _player.PlaybackSession.Position = TimeSpan.FromTicks((long)(length.Ticks * Math.Clamp(fraction, 0, 1)));
    }

    /// <summary>Moves to the next speed: 1x, 1.5x, 2x, then 1x again.</summary>
    public void NextSpeed()
    {
        var index = Array.IndexOf(Speeds, Speed);
        Speed = Speeds[(index + 1) % Speeds.Length];
        _player.PlaybackSession.PlaybackRate = Speed;
        Changed?.Invoke();
    }

    public void Stop()
    {
        _player.Pause();
        _player.Source = null;
        Message = null;
        Voice = null;
        _queue.Clear();
        Changed?.Invoke();
    }

    private async void PlayNext()
    {
        if (_queue.Count == 0)
        {
            Stop();
            return;
        }
        var (message, voice) = _queue[0];
        _queue.RemoveAt(0);
        await LoadAsync(message, voice);
    }

    private void OnUi(Action action) => _ui?.TryEnqueue(() => action());
}
