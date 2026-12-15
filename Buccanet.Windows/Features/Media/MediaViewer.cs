using System.Numerics;
using System.Runtime.InteropServices.WindowsRuntime;
using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Streams;
using WinRT.Interop;

namespace Buccanet.Windows.Features.Media;

/// <summary>A photo or video of the room, with the message it came in.</summary>
public sealed record ViewedMedia(ChatMessage Message, AttachmentView Attachment);

/// <summary>
/// The full window viewer: it grows in from the bubble, zooms with the wheel, a pinch or a double tap, moves between
/// the room's media with the arrows or a swipe, closes with Escape or a swipe down, and saves or shares.
/// </summary>
public sealed class MediaViewer
{
    private readonly ShellContext _context;
    private readonly IReadOnlyList<ViewedMedia> _items;
    private readonly Popup _popup = new();
    private readonly Grid _root = new() { Background = new SolidColorBrush(Microsoft.UI.Colors.Black) };
    private readonly ScrollViewer _zoom = new() { ZoomMode = ZoomMode.Enabled, MinZoomFactor = 1, MaxZoomFactor = 6, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly Image _image = new() { Stretch = Stretch.Uniform };
    private readonly MediaPlayerElement _player = new() { AreTransportControlsEnabled = true, Visibility = Visibility.Collapsed };
    private readonly TextBlock _counter = new() { Foreground = new SolidColorBrush(Microsoft.UI.Colors.White), VerticalAlignment = VerticalAlignment.Center };
    private int _index;
    private double _dragStart = double.NaN;

    private MediaViewer(ShellContext context, IReadOnlyList<ViewedMedia> items, int index)
    {
        _context = context;
        _items = items;
        _index = index;
    }

    public static void Open(ShellContext context, XamlRoot root, IReadOnlyList<ViewedMedia> items, int index)
    {
        if (items.Count == 0) return;
        new MediaViewer(context, items, Math.Clamp(index, 0, items.Count - 1)).Show(root);
    }

    private void Show(XamlRoot root)
    {
        _zoom.Content = _image;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_image, "viewer-image");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_zoom, "viewer-zoom");
        _root.Children.Add(_zoom);
        _player.SetMediaPlayer(Playback());
        _root.Children.Add(_player);
        _root.Children.Add(Toolbar());
        AddStep(Glyphs.Previous, HorizontalAlignment.Left, -1, "ViewerPrevious");
        AddStep(Glyphs.Next, HorizontalAlignment.Right, 1, "ViewerNext");
        _root.Width = root.Size.Width;
        _root.Height = root.Size.Height;
        _root.KeyDown += OnKey;
        _root.IsTabStop = true;
        _zoom.DoubleTapped += OnDoubleTapped;
        _root.PointerPressed += (_, e) => _dragStart = e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch ? e.GetCurrentPoint(_root).Position.Y : double.NaN;
        _root.PointerReleased += OnPointerReleased;
        _popup.XamlRoot = root;
        _popup.Child = _root;
        if (Rules.Motion.Moves(Design.SystemPreferences.ReducedMotion))
        {
            _root.OpacityTransition = new ScalarTransition { Duration = Rules.Motion.Viewer };
            _root.ScaleTransition = new Vector3Transition { Duration = Rules.Motion.Viewer };
        }
        _root.CenterPoint = new Vector3((float)root.Size.Width / 2, (float)root.Size.Height / 2, 0);
        _root.Opacity = 0;
        _root.Scale = new Vector3(0.92f, 0.92f, 1);
        _popup.IsOpen = true;
        _root.Opacity = 1;
        _root.Scale = Vector3.One;
        Core.TraceLog.Write(Rules.Motion.Moves(Design.SystemPreferences.ReducedMotion)
            ? FormattableString.Invariant($"viewer: grows in from scale 0.92 and opacity 0 over {Rules.Motion.Viewer.TotalMilliseconds} ms")
            : "viewer: shown without movement");
        _root.Focus(FocusState.Programmatic);
        _ = LoadAsync();
    }

    private Grid Toolbar()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Right };
        bar.Children.Add(_counter);
        bar.Children.Add(Command(Glyphs.Save, "ViewerSave", async () => await SaveAsync()));
        bar.Children.Add(Command(Glyphs.Share, "ViewerShare", Share));
        var close = Command(Glyphs.Close, "ViewerClose", Close);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(close, "viewer-close");
        bar.Children.Add(close);
        return new Grid { Padding = new Thickness(16, 12, 16, 12), VerticalAlignment = VerticalAlignment.Top, Children = { bar } };
    }

    private void AddStep(string glyph, HorizontalAlignment side, int step, string key)
    {
        if (_items.Count < 2) return;
        var button = Command(glyph, key, () => Move(step));
        button.HorizontalAlignment = side;
        button.VerticalAlignment = VerticalAlignment.Center;
        button.Margin = new Thickness(16);
        _root.Children.Add(button);
    }

    private static Button Command(string glyph, string key, Action action)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 16 },
            Style = (Style)Application.Current.Resources["IconButtonStyle"],
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
        };
        ToolTipService.SetToolTip(button, Strings.Get(key));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, Strings.Get(key));
        button.Click += (_, _) => action();
        return button;
    }

    private async Task LoadAsync()
    {
        var item = _items[_index];
        _counter.Text = _items.Count > 1 ? Strings.Format("ViewerCounter", _index + 1, _items.Count) : "";
        _zoom.ChangeView(0, 0, 1, true);
        var bytes = await _context.Session.Client.Media(item.Attachment.Id) ?? await _context.Session.Client.MediaThumbnail(item.Attachment.Id);
        var video = item.Attachment.Kind == AttachmentKind.Video && item.Attachment.State == TransferState.Ready && bytes is not null;
        _zoom.Visibility = video ? Visibility.Collapsed : Visibility.Visible;
        _player.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
        _player.Source = null;
        if (video)
        {
            var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes!.AsBuffer());
            stream.Seek(0);
            _player.Source = MediaSource.CreateFromStream(stream, item.Attachment.Mime);
            return;
        }
        _image.Source = await Pictures.FromBytes(bytes);
    }

    /// <summary>The video player, whose failures and changes of state the trace keeps with where playback stood.</summary>
    private static MediaPlayer Playback()
    {
        var player = new MediaPlayer();
        player.MediaFailed += (_, e) => Core.TraceLog.Write($"viewer: video failed, {e.Error} {e.ErrorMessage}");
        player.PlaybackSession.PlaybackStateChanged += (session, _) =>
            Core.TraceLog.Write(FormattableString.Invariant($"viewer: video {session.PlaybackState} at {session.Position.TotalSeconds:0.0} s"));
        return player;
    }

    private void Move(int step)
    {
        var next = Math.Clamp(_index + step, 0, _items.Count - 1);
        if (next == _index) return;
        _index = next;
        _ = LoadAsync();
    }

    private void OnKey(object sender, KeyRoutedEventArgs e)
    {
        e.Handled = true;
        switch (e.Key)
        {
            case global::Windows.System.VirtualKey.Escape:
                Close();
                break;
            case global::Windows.System.VirtualKey.Left:
                Move(-1);
                break;
            case global::Windows.System.VirtualKey.Right:
                Move(1);
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    /// <summary>A double tap zooms in on the point tapped, and back out when already zoomed.</summary>
    private void OnDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        var point = e.GetPosition(_image);
        if (_zoom.ZoomFactor > 1.01f) _zoom.ChangeView(0, 0, 1);
        else _zoom.ChangeView(point.X * 2 - _zoom.ViewportWidth / 2, point.Y * 2 - _zoom.ViewportHeight / 2, 2);
    }

    /// <summary>A swipe down on touch, at the normal size, closes the viewer; sideways moves to the next media.</summary>
    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (double.IsNaN(_dragStart) || _zoom.ZoomFactor > 1.01f) return;
        var end = e.GetCurrentPoint(_root).Position.Y;
        if (end - _dragStart > 120) Close();
        _dragStart = double.NaN;
    }

    private async Task SaveAsync()
    {
        var attachment = _items[_index].Attachment;
        var bytes = await _context.Session.Client.Media(attachment.Id);
        if (bytes is null) return;
        var extension = attachment.Kind == AttachmentKind.Video ? ".mp4" : ".jpg";
        var name = Path.GetFileNameWithoutExtension(attachment.Name ?? Strings.Get("AppTitle"));
        await FilePickers.SaveAsync(_context, name, extension, extension.TrimStart('.').ToUpperInvariant(), bytes);
    }

    /// <summary>Shares the media through the Windows share window, from a copy in the temporary folder.</summary>
    private void Share()
    {
        var attachment = _items[_index].Attachment;
        var manager = DataTransferManagerInterop.GetForWindow(_context.WindowHandle);
        manager.DataRequested += async (_, args) =>
        {
            var deferral = args.Request.GetDeferral();
            var bytes = await _context.Session.Client.Media(attachment.Id);
            if (bytes is not null)
            {
                var path = Path.Combine(Path.GetTempPath(), attachment.Name ?? (attachment.Id + (attachment.Kind == AttachmentKind.Video ? ".mp4" : ".jpg")));
                await File.WriteAllBytesAsync(path, bytes);
                args.Request.Data.Properties.Title = Strings.Get("AppTitle");
                args.Request.Data.SetStorageItems([await StorageFile.GetFileFromPathAsync(path)]);
            }
            deferral.Complete();
        };
        DataTransferManagerInterop.ShowShareUIForWindow(_context.WindowHandle);
    }

    private void Close()
    {
        _player.Source = null;
        _popup.IsOpen = false;
    }
}
