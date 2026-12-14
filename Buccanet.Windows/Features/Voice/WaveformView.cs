using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Buccanet.Windows.Features.Voice;

/// <summary>Bars of a voice message's loudness; the part already played takes the accent colour.</summary>
public sealed partial class WaveformView : StackPanel
{
    /// <summary>The bars, for UI Automation: a panel has no peer of its own.</summary>
    protected override Microsoft.UI.Xaml.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new Design.NamedAutomationPeer(this, Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Image);

    private const double BarWidth = 3;
    private const double MaxBar = 28;
    private readonly List<Rectangle> _bars = new();

    public WaveformView()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 2;
        Height = MaxBar;
        VerticalAlignment = VerticalAlignment.Center;
        ActualThemeChanged += (_, _) => Paint(_played);
    }

    private double _played;

    public void Show(IReadOnlyList<byte> levels, int count = 0)
    {
        Children.Clear();
        _bars.Clear();
        var shown = count > 0 ? Resample(levels, count) : levels;
        foreach (var level in shown) Add(level);
        Paint(_played);
    }

    /// <summary>
    /// Adds bars at the end, as the recording goes, keeping the last ones that fit; only those are drawn, however many
    /// levels came since the last time.
    /// </summary>
    public void Push(IReadOnlyList<byte> levels, int keep)
    {
        foreach (var level in levels.Skip(Math.Max(0, levels.Count - keep))) Add(level);
        while (_bars.Count > keep)
        {
            Children.RemoveAt(0);
            _bars.RemoveAt(0);
        }
        Paint(0);
    }

    public void Paint(double played)
    {
        _played = played;
        var accent = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"];
        var rest = (Brush)Application.Current.Resources["MetaBrush"];
        var reached = (int)Math.Round(played * _bars.Count);
        for (var i = 0; i < _bars.Count; i++) _bars[i].Fill = i < reached ? accent : rest;
    }

    private void Add(byte level)
    {
        var bar = new Rectangle { Width = BarWidth, Height = Math.Max(3, level / 255.0 * MaxBar), RadiusX = 1.5, RadiusY = 1.5, VerticalAlignment = VerticalAlignment.Center };
        _bars.Add(bar);
        Children.Add(bar);
    }

    private static List<byte> Resample(IReadOnlyList<byte> levels, int count)
    {
        if (levels.Count == 0) return Enumerable.Repeat((byte)20, count).ToList();
        return Enumerable.Range(0, count).Select(i => levels[i * levels.Count / count]).ToList();
    }
}
