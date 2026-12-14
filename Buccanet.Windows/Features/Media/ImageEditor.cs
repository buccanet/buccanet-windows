using Buccanet.Windows.Design;
using Buccanet.Windows.Rules;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Storage;

namespace Buccanet.Windows.Features.Media;

public enum EditorTool
{
    None,
    Crop,
    Draw,
}

/// <summary>
/// The picture being prepared, at the size that fits, with the person's drawing and crop on top. Points are kept in
/// fractions of the picture, so they apply as they are to the full resolution picture that goes out.
/// </summary>
public sealed partial class ImageEditor : Grid
{
    private const double StrokeFraction = 0.008;
    private readonly Image _image = new() { Stretch = Stretch.Fill };
    private readonly Canvas _ink = new() { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
    private readonly Rectangle _cropFrame = new() { StrokeThickness = 2, Visibility = Visibility.Collapsed };
    private readonly double _maxWidth;
    private readonly double _maxHeight;
    private List<UnitPoint>? _drawing;
    private Polyline? _line;
    private UnitPoint _cropStart;

    public ImageEditor(double maxWidth, double maxHeight)
    {
        _maxWidth = maxWidth;
        _maxHeight = maxHeight;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        _cropFrame.Stroke = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"];
        Children.Add(_image);
        Children.Add(_ink);
        _ink.Children.Add(_cropFrame);
        _ink.PointerPressed += OnPressed;
        _ink.PointerMoved += OnMoved;
        _ink.PointerReleased += OnReleased;
    }

    /// <summary>The picture being edited, for UI Automation: a panel has no peer of its own.</summary>
    protected override Microsoft.UI.Xaml.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new Design.NamedAutomationPeer(this, Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Image);

    public EditorTool Tool { get; set; }

    public global::Windows.UI.Color Colour { get; set; } = Microsoft.UI.Colors.Red;

    public ImageEdits Edits { get; private set; } = ImageEdits.None;

    /// <summary>Shows the picture as it will go out, turned by the edits; the drawing and crop show over it.</summary>
    public async Task ShowAsync(StorageFile file, ImageEdits edits)
    {
        Edits = edits;
        using var source = await file.OpenReadAsync();
        var (jpeg, width, height, _) = await MediaPreparation.EncodePicture(source, edits with { Crop = UnitRect.Whole, Strokes = [] }, 1280);
        var (boxWidth, boxHeight) = Fit(width, height);
        Width = boxWidth;
        Height = boxHeight;
        _image.Source = await Pictures.FromBytes(jpeg);
        Redraw();
    }

    private (double Width, double Height) Fit(uint width, uint height)
    {
        var scale = Math.Min(_maxWidth / Math.Max(1, width), _maxHeight / Math.Max(1, height));
        return (width * scale, height * scale);
    }

    public void Undo()
    {
        if (Edits.Strokes.Count == 0) return;
        Edits = Edits with { Strokes = Edits.Strokes.Take(Edits.Strokes.Count - 1).ToList() };
        Redraw();
    }

    public void ResetCrop()
    {
        Edits = Edits with { Crop = UnitRect.Whole };
        Redraw();
    }

    private void Redraw()
    {
        foreach (var old in _ink.Children.OfType<Polyline>().ToList()) _ink.Children.Remove(old);
        foreach (var stroke in Edits.Strokes) _ink.Children.Add(Line(stroke));
        var crop = Edits.Crop;
        _cropFrame.Visibility = crop.IsWhole ? Visibility.Collapsed : Visibility.Visible;
        Canvas.SetLeft(_cropFrame, crop.X * Width);
        Canvas.SetTop(_cropFrame, crop.Y * Height);
        _cropFrame.Width = crop.Width * Width;
        _cropFrame.Height = crop.Height * Height;
    }

    private Polyline Line(Stroke stroke)
    {
        var line = new Polyline
        {
            Stroke = new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, stroke.Red, stroke.Green, stroke.Blue)),
            StrokeThickness = stroke.Width * Width,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
        foreach (var point in stroke.Points) line.Points.Add(new global::Windows.Foundation.Point(point.X * Width, point.Y * Height));
        return line;
    }

    private UnitPoint At(PointerRoutedEventArgs e)
    {
        var position = e.GetCurrentPoint(_ink).Position;
        return new UnitPoint(Math.Clamp(position.X / Width, 0, 1), Math.Clamp(position.Y / Height, 0, 1));
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        if (Tool == EditorTool.None) return;
        _ink.CapturePointer(e.Pointer);
        var at = At(e);
        if (Tool == EditorTool.Crop)
        {
            _cropStart = at;
            return;
        }
        _drawing = [at];
        _line = Line(new Stroke(_drawing, Colour.B, Colour.G, Colour.R, StrokeFraction));
        _ink.Children.Add(_line);
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!e.Pointer.IsInContact && e.Pointer.PointerDeviceType != PointerDeviceType.Mouse) return;
        if (!e.GetCurrentPoint(_ink).Properties.IsLeftButtonPressed && e.Pointer.PointerDeviceType == PointerDeviceType.Mouse) return;
        var at = At(e);
        if (Tool == EditorTool.Crop)
        {
            Edits = Edits with { Crop = Between(_cropStart, at) };
            Redraw();
            return;
        }
        if (_drawing is null || _line is null) return;
        _drawing.Add(at);
        _line.Points.Add(new global::Windows.Foundation.Point(at.X * Width, at.Y * Height));
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        _ink.ReleasePointerCapture(e.Pointer);
        if (Tool == EditorTool.Crop && (Edits.Crop.Width < 0.05 || Edits.Crop.Height < 0.05)) ResetCrop();
        if (_drawing is null) return;
        Edits = Edits with { Strokes = [.. Edits.Strokes, new Stroke(_drawing, Colour.B, Colour.G, Colour.R, StrokeFraction)] };
        _drawing = null;
        _line = null;
    }

    private static UnitRect Between(UnitPoint a, UnitPoint b) =>
        new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
}
