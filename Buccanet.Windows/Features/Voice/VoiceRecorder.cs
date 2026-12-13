using System.Diagnostics;
using System.Runtime.InteropServices;
using Buccanet.Sdk;
using Buccanet.Windows.Rules;
using Windows.Media;
using Windows.Media.Audio;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Media.Render;
using Windows.Storage;
using WinRT;

namespace Buccanet.Windows.Features.Voice;

[ComImport]
[Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal unsafe interface IMemoryBufferByteAccess
{
    void GetBuffer(out byte* buffer, out uint capacity);
}

/// <summary>
/// Records a voice message with MediaCapture to AAC in an M4A file, with pause and resume. An audio graph on the same
/// microphone measures the loudness for the live waveform. Windows asks for the microphone the first time.
/// </summary>
public sealed class VoiceRecorder
{
    private readonly List<float> _levels = new();
    private readonly Stopwatch _clock = new();
    private MediaCapture? _capture;
    private LowLagMediaRecording? _recording;
    private StorageFile? _file;
    private AudioGraph? _graph;
    private AudioFrameOutputNode? _meter;

    /// <summary>
    /// The recording cannot go on: the microphone went away, another app took it, the default microphone changed, or
    /// a limit was reached. Raised on a background thread; what was recorded so far is still there to finish.
    /// </summary>
    public event Action? Interrupted;

    /// <summary>A loudness between 0 and 1, about a hundred times a second, on the audio thread.</summary>
    public event Action<float>? Level;

    public TimeSpan Elapsed => _clock.Elapsed;

    public bool Paused { get; private set; }

    public async Task StartAsync()
    {
        _capture = new MediaCapture();
        await _capture.InitializeAsync(new MediaCaptureInitializationSettings { StreamingCaptureMode = StreamingCaptureMode.Audio, MediaCategory = MediaCategory.Speech });
        _capture.Failed += (_, _) => Interrupted?.Invoke();
        _capture.RecordLimitationExceeded += _ => Interrupted?.Invoke();
        global::Windows.Media.Devices.MediaDevice.DefaultAudioCaptureDeviceChanged += OnDeviceChanged;
        var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetTempPath());
        _file = await folder.CreateFileAsync("buccanet-voice.m4a", CreationCollisionOption.GenerateUniqueName);
        _recording = await _capture.PrepareLowLagRecordToStorageFileAsync(MediaEncodingProfile.CreateM4a(AudioEncodingQuality.Medium), _file);
        await _recording.StartAsync();
        _clock.Restart();
        await StartMeterAsync();
    }

    public async Task PauseAsync()
    {
        if (_recording is null || Paused) return;
        await _recording.PauseAsync(global::Windows.Media.Devices.MediaCapturePauseBehavior.RetainHardwareResources);
        _clock.Stop();
        _graph?.Stop();
        Paused = true;
    }

    public async Task ResumeAsync()
    {
        if (_recording is null || !Paused) return;
        await _recording.ResumeAsync();
        _clock.Start();
        _graph?.Start();
        Paused = false;
    }

    /// <summary>Ends the recording and hands it over as a voice attachment with its length and waveform.</summary>
    public async Task<AttachmentDraft?> FinishAsync()
    {
        var file = await StopAsync();
        if (file is null) return null;
        try
        {
            var bytes = await File.ReadAllBytesAsync(file.Path);
            var waveform = MediaRules.Waveform(_levels);
            return new AttachmentDraft(AttachmentKind.Voice, "audio/mp4", "voice.m4a", bytes, null, null, (ulong)_clock.Elapsed.TotalMilliseconds, waveform, []);
        }
        finally
        {
            await file.DeleteAsync(StorageDeleteOption.PermanentDelete);
        }
    }

    public async Task CancelAsync()
    {
        var file = await StopAsync();
        if (file is not null) await file.DeleteAsync(StorageDeleteOption.PermanentDelete);
    }

    private void OnDeviceChanged(object sender, global::Windows.Media.Devices.DefaultAudioCaptureDeviceChangedEventArgs args) => Interrupted?.Invoke();

    private async Task<StorageFile?> StopAsync()
    {
        global::Windows.Media.Devices.MediaDevice.DefaultAudioCaptureDeviceChanged -= OnDeviceChanged;
        _clock.Stop();
        _graph?.Stop();
        _graph?.Dispose();
        _graph = null;
        if (_recording is not null)
        {
            try
            {
                await _recording.StopAsync();
                await _recording.FinishAsync();
            }
            catch (Exception error)
            {
                // A device that went away fails the stop; the file still holds what was written before.
                Core.ErrorLog.Write(error);
            }
            _recording = null;
        }
        _capture?.Dispose();
        _capture = null;
        var file = _file;
        _file = null;
        return file;
    }

    private async Task StartMeterAsync()
    {
        var created = await AudioGraph.CreateAsync(new AudioGraphSettings(AudioRenderCategory.Speech));
        if (created.Status != AudioGraphCreationStatus.Success) return;
        _graph = created.Graph;
        var input = await _graph.CreateDeviceInputNodeAsync(MediaCategory.Speech);
        if (input.Status != AudioDeviceNodeCreationStatus.Success) return;
        _meter = _graph.CreateFrameOutputNode();
        input.DeviceInputNode.AddOutgoingConnection(_meter);
        _graph.QuantumStarted += (_, _) => Measure();
        _graph.Start();
    }

    private void Measure()
    {
        if (_meter is null) return;
        using var frame = _meter.GetFrame();
        var level = Loudness(frame);
        _levels.Add(level);
        Level?.Invoke(level);
    }

    /// <summary>The root mean square of a frame of 32 bit float samples, lifted so speech fills the bars.</summary>
    private static unsafe float Loudness(AudioFrame frame)
    {
        using var buffer = frame.LockBuffer(AudioBufferAccessMode.Read);
        using var reference = buffer.CreateReference();
        reference.As<IMemoryBufferByteAccess>().GetBuffer(out var data, out var capacity);
        var samples = (float*)data;
        var count = (int)(capacity / sizeof(float));
        if (count == 0) return 0;
        double sum = 0;
        for (var i = 0; i < count; i++) sum += samples[i] * samples[i];
        return (float)Math.Min(1, Math.Sqrt(sum / count) * 4);
    }
}
