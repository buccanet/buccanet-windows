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
/// Records a voice message through an audio graph: the microphone, or the sound file a test names, flows to an AAC
/// file in M4A and to a meter that measures the loudness for the live waveform. Pausing stops the graph and resuming
/// starts it again. Windows asks for the microphone the first time.
/// </summary>
public sealed class VoiceRecorder
{
    private readonly List<float> _levels = new();
    private readonly Stopwatch _clock = new();
    private AudioGraph? _graph;
    private AudioFileOutputNode? _output;
    private AudioFrameOutputNode? _meter;
    private StorageFile? _file;
    private TimeSpan? _quantum;
    private TimeSpan _rendered;

    /// <summary>
    /// The recording cannot go on: the microphone went away, another app took it, the default microphone changed, or
    /// the audio device failed. Raised on a background thread; what was recorded so far is still there to finish.
    /// </summary>
    public event Action? Interrupted;

    private readonly object _levelsGate = new();
    private int _taken;

    public TimeSpan Elapsed => _clock.Elapsed;

    /// <summary>
    /// The loudness measured since the last call, each between 0 and 1, for the live waveform to take at its own pace:
    /// the audio thread measures a hundred times a second, more than the window needs to draw.
    /// </summary>
    public float[] TakeLevels()
    {
        lock (_levelsGate)
        {
            var fresh = _levels.GetRange(_taken, _levels.Count - _taken).ToArray();
            _taken = _levels.Count;
            if (fresh.Length > 1000) Core.TraceLog.Write($"voice: {fresh.Length} levels in one tick");
            return fresh;
        }
    }

    public bool Paused { get; private set; }

    public async Task StartAsync()
    {
        var created = await AudioGraph.CreateAsync(new AudioGraphSettings(AudioRenderCategory.Speech));
        Core.TraceLog.Write($"voice: audio graph {created.Status}");
        if (created.Status != AudioGraphCreationStatus.Success) throw new InvalidOperationException($"audio graph: {created.Status}");
        _graph = created.Graph;
        _graph.UnrecoverableErrorOccurred += (_, _) => Interrupted?.Invoke();
        var input = await InputAsync(_graph);
        var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetTempPath());
        _file = await folder.CreateFileAsync("buccanet-voice.m4a", CreationCollisionOption.GenerateUniqueName);
        var output = await _graph.CreateFileOutputNodeAsync(_file, MediaEncodingProfile.CreateM4a(AudioEncodingQuality.Medium));
        if (output.Status != AudioFileNodeCreationStatus.Success) throw new InvalidOperationException($"voice file: {output.Status}");
        _output = output.FileOutputNode;
        _meter = _graph.CreateFrameOutputNode();
        input.AddOutgoingConnection(_output);
        input.AddOutgoingConnection(_meter);
        await PaceAsync(_graph, input);
        _graph.QuantumStarted += (_, _) =>
        {
            Wait();
            Measure();
        };
        global::Windows.Media.Devices.MediaDevice.DefaultAudioCaptureDeviceChanged += OnDeviceChanged;
        _clock.Restart();
        _graph.Start();
        Core.TraceLog.Write($"voice: recording from {(Shell.LaunchOptions.VoiceInput is null ? "the microphone" : "a sound file")}");
    }

    /// <summary>The microphone, or the sound file named at launch, played in a loop as if spoken.</summary>
    private static async Task<IAudioInputNode> InputAsync(AudioGraph graph)
    {
        if (Shell.LaunchOptions.VoiceInput is { } path)
        {
            var file = await graph.CreateFileInputNodeAsync(await StorageFile.GetFileFromPathAsync(path));
            if (file.Status != AudioFileNodeCreationStatus.Success) throw new InvalidOperationException($"voice input file: {file.Status}");
            file.FileInputNode.LoopCount = null;
            return file.FileInputNode;
        }
        var device = await graph.CreateDeviceInputNodeAsync(MediaCategory.Speech);
        if (device.Status != AudioDeviceNodeCreationStatus.Success) throw new UnauthorizedAccessException($"microphone: {device.Status}");
        return device.DeviceInputNode;
    }

    /// <summary>
    /// A sound file has no clock of its own, so a graph without a device runs through it as fast as it can: a silent
    /// route to the speakers paces it when the machine has speakers, else each quantum waits for its moment.
    /// </summary>
    private async Task PaceAsync(AudioGraph graph, IAudioInputNode input)
    {
        if (Shell.LaunchOptions.VoiceInput is null) return;
        var speakers = await graph.CreateDeviceOutputNodeAsync();
        Core.TraceLog.Write($"voice: paced by the speakers {speakers.Status}");
        if (speakers.Status == AudioDeviceNodeCreationStatus.Success)
        {
            speakers.DeviceOutputNode.OutgoingGain = 0;
            input.AddOutgoingConnection(speakers.DeviceOutputNode);
            return;
        }
        _quantum = TimeSpan.FromSeconds((double)graph.SamplesPerQuantum / graph.EncodingProperties.SampleRate);
    }

    /// <summary>
    /// On the graph's thread, before a quantum: when the graph has no clock, waits until the audio taken so far is
    /// no longer ahead of the time recorded.
    /// </summary>
    private void Wait()
    {
        if (_quantum is not { } quantum) return;
        _rendered += quantum;
        var ahead = _rendered - _clock.Elapsed;
        if (ahead > TimeSpan.Zero) Thread.Sleep(ahead);
    }

    public Task PauseAsync()
    {
        if (_graph is null || Paused) return Task.CompletedTask;
        _graph.Stop();
        _clock.Stop();
        Paused = true;
        return Task.CompletedTask;
    }

    public Task ResumeAsync()
    {
        if (_graph is null || !Paused) return Task.CompletedTask;
        _graph.Start();
        _clock.Start();
        Paused = false;
        return Task.CompletedTask;
    }

    /// <summary>Ends the recording and hands it over as a voice attachment with its length and waveform.</summary>
    public async Task<AttachmentDraft?> FinishAsync()
    {
        var file = await StopAsync();
        if (file is null) return null;
        try
        {
            var bytes = await File.ReadAllBytesAsync(file.Path);
            byte[] waveform;
            lock (_levelsGate) waveform = MediaRules.Waveform(_levels);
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

    /// <summary>Stops the graph and closes the file, which keeps what was written before a device went away.</summary>
    private async Task<StorageFile?> StopAsync()
    {
        global::Windows.Media.Devices.MediaDevice.DefaultAudioCaptureDeviceChanged -= OnDeviceChanged;
        _clock.Stop();
        _graph?.Stop();
        if (_output is not null)
        {
            var closed = await _output.FinalizeAsync();
            if (closed != global::Windows.Media.Transcoding.TranscodeFailureReason.None) Core.ErrorLog.Write(new InvalidOperationException($"voice file: {closed}"));
            _output = null;
        }
        _graph?.Dispose();
        _graph = null;
        var file = _file;
        _file = null;
        return file;
    }

    private void Measure()
    {
        if (_meter is null) return;
        using var frame = _meter.GetFrame();
        var level = Loudness(frame);
        lock (_levelsGate) _levels.Add(level);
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
