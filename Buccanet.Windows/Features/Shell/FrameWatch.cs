using System.Diagnostics;
using Buccanet.Windows.Core;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Shell;

/// <summary>
/// How long the UI thread goes between two frames, for a walk that asks for it at launch: each second the trace keeps
/// the longest gap, so a layout that holds the window still shows as a long one. Watching makes every frame render,
/// so the app does it only when asked.
/// </summary>
public static class FrameWatch
{
    private static readonly Stopwatch SinceFrame = new();
    private static readonly Stopwatch SinceTrace = new();
    private static double _longest;

    public static void Start()
    {
        if (!LaunchOptions.WatchFrames) return;
        SinceFrame.Start();
        SinceTrace.Start();
        CompositionTarget.Rendering += OnFrame;
    }

    private static void OnFrame(object? sender, object e)
    {
        _longest = Math.Max(_longest, SinceFrame.Elapsed.TotalMilliseconds);
        SinceFrame.Restart();
        if (SinceTrace.ElapsedMilliseconds < 1000) return;
        TraceLog.Write(FormattableString.Invariant($"frames: longest gap {_longest:0} ms"));
        _longest = 0;
        SinceTrace.Restart();
    }
}
