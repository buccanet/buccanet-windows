using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Storage;

namespace Buccanet.Windows.Features.Media;

/// <summary>A picked file on its way out: its edits and its own caption.</summary>
public sealed class PreviewItem(StorageFile file)
{
    public StorageFile File { get; } = file;
    public ImageEdits Edits { get; set; } = ImageEdits.None;
    public string Caption { get; set; } = "";
    public bool IsImage => MediaPreparation.KindOf(File.ContentType) == AttachmentKind.Image;
}

/// <summary>
/// The screen before sending: each item numbered in the order picked, with its caption; pictures turn, crop and take
/// a drawing in colours with undo; HD sends larger pictures.
/// </summary>
public sealed class MediaPreviewDialog
{
    private static readonly global::Windows.UI.Color[] Colours =
    [
        Microsoft.UI.Colors.Red, Microsoft.UI.Colors.Orange, Microsoft.UI.Colors.Yellow, Microsoft.UI.Colors.LimeGreen,
        Microsoft.UI.Colors.DeepSkyBlue, Microsoft.UI.Colors.White, Microsoft.UI.Colors.Black,
    ];

    private readonly List<PreviewItem> _items;
    private readonly ImageEditor _editor = new(520, 340);
    private readonly TextBox _caption = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 96 };
    private readonly StackPanel _strip = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    private readonly StackPanel _tools = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
    private readonly TextBlock _fileName = new() { Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly ToggleButton _hd = new() { Content = Strings.Get("MediaHd") };
    private int _current;

    private MediaPreviewDialog(IEnumerable<StorageFile> files) => _items = files.Take(MediaRules.MaxAttachments).Select(file => new PreviewItem(file)).ToList();

    /// <summary>Shows the items and returns them with their edits once the person sends, or nothing.</summary>
    public static async Task<(List<PreviewItem> Items, bool Hd)?> ShowAsync(XamlRoot root, IEnumerable<StorageFile> files)
    {
        var preview = new MediaPreviewDialog(files);
        if (preview._items.Count == 0) return null;
        _ = preview.SelectAsync(0);
        var dialog = new ContentDialog
        {
            Title = Strings.Get("MediaPreviewTitle"),
            Content = preview.Body(),
            PrimaryButtonText = Strings.Get("SendButtonName"),
            CloseButtonText = Strings.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = root,
        };
        dialog.Resources["ContentDialogMaxWidth"] = 640.0;
        var sent = await dialog.ShowAsync() == ContentDialogResult.Primary;
        preview.Keep();
        var hd = preview._hd.IsChecked == true;
        return sent && preview._items.Count > 0 ? (preview._items.Select(item => { item.Edits = item.Edits with { Hd = hd }; return item; }).ToList(), hd) : null;
    }

    private StackPanel Body()
    {
        _caption.PlaceholderText = Strings.Get("MediaCaption");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_caption, Strings.Get("MediaCaption"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_caption, "media-caption");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_hd, "media-hd");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_editor, "media-editor");
        var stage = new Grid { Height = 340, Children = { _fileName, _editor } };
        return new StackPanel
        {
            Spacing = 12,
            Width = 560,
            Children = { stage, _tools, _caption, new ScrollViewer { Content = _strip, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollMode = ScrollMode.Disabled } },
        };
    }

    private void Keep()
    {
        if (_current < _items.Count)
        {
            _items[_current].Caption = _caption.Text;
            _items[_current].Edits = _editor.Edits;
        }
    }

    private async Task SelectAsync(int index)
    {
        Keep();
        _current = index;
        var item = _items[index];
        _caption.Text = item.Caption;
        _fileName.Text = item.IsImage ? "" : item.File.Name;
        _editor.Visibility = item.IsImage ? Visibility.Visible : Visibility.Collapsed;
        if (item.IsImage) await _editor.ShowAsync(item.File, item.Edits);
        ShowTools(item);
        ShowStrip();
    }

    private void ShowTools(PreviewItem item)
    {
        _tools.Children.Clear();
        if (item.IsImage)
        {
            _tools.Children.Add(Tool(Glyphs.Rotate, "MediaRotate", async () =>
            {
                item.Edits = _editor.Edits with { QuarterTurns = (_editor.Edits.QuarterTurns + 1) % 4, Crop = UnitRect.Whole, Strokes = [] };
                await _editor.ShowAsync(item.File, item.Edits);
            }));
            _tools.Children.Add(Toggle(Glyphs.Crop, "MediaCrop", EditorTool.Crop));
            _tools.Children.Add(Toggle(Glyphs.Draw, "MediaDraw", EditorTool.Draw));
            foreach (var colour in Colours) _tools.Children.Add(Swatch(colour));
            _tools.Children.Add(Tool(Glyphs.Undo, "MediaUndo", () => { _editor.Undo(); return Task.CompletedTask; }));
        }
        _tools.Children.Add(_hd);
    }

    private Button Tool(string glyph, string key, Func<Task> action)
    {
        var button = new Button { Content = new FontIcon { Glyph = glyph, FontSize = 16 }, Style = (Style)Application.Current.Resources["IconButtonStyle"] };
        Name(button, key);
        button.Click += async (_, _) => await action();
        return button;
    }

    private ToggleButton Toggle(string glyph, string key, EditorTool tool)
    {
        var button = new ToggleButton { Content = new FontIcon { Glyph = glyph, FontSize = 16 }, IsChecked = _editor.Tool == tool };
        Name(button, key);
        button.Click += (_, _) =>
        {
            _editor.Tool = button.IsChecked == true ? tool : EditorTool.None;
            ShowTools(_items[_current]);
        };
        return button;
    }

    private Button Swatch(global::Windows.UI.Color colour)
    {
        var swatch = new Button
        {
            Width = 24,
            Height = 24,
            MinWidth = 24,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(colour),
            BorderThickness = new Thickness(_editor.Colour == colour ? 3 : 1),
            BorderBrush = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"],
        };
        Name(swatch, "MediaColour");
        swatch.Click += (_, _) =>
        {
            _editor.Colour = colour;
            _editor.Tool = EditorTool.Draw;
            ShowTools(_items[_current]);
        };
        return swatch;
    }

    /// <summary>The items in the order picked, numbered, with the one shown marked and a way to take one out.</summary>
    private void ShowStrip()
    {
        _strip.Children.Clear();
        for (var i = 0; i < _items.Count; i++)
        {
            var index = i;
            var number = new ToggleButton { Content = (i + 1).ToString(Strings.Culture), IsChecked = i == _current, MinWidth = 40 };
            Name(number, "MediaItem");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(number, $"MediaItem-{i + 1}");
            number.Click += async (_, _) => await SelectAsync(index);
            var remove = new Button { Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 10 }, Style = (Style)Application.Current.Resources["IconButtonStyle"], MinWidth = 24, MinHeight = 24, Padding = new Thickness(2) };
            Name(remove, "MediaRemove");
            remove.Click += async (_, _) => await RemoveAsync(index);
            _strip.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { number, remove } });
        }
    }

    private async Task RemoveAsync(int index)
    {
        Keep();
        _items.RemoveAt(index);
        _current = -1;
        if (_items.Count == 0)
        {
            ShowStrip();
            return;
        }
        _current = 0;
        await SelectAsync(Math.Min(index, _items.Count - 1));
    }

    /// <summary>Names a tool by its key, for its tooltip and for UI Automation, which also finds it by the key.</summary>
    private static void Name(FrameworkElement element, string key)
    {
        ToolTipService.SetToolTip(element, Strings.Get(key));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(element, Strings.Get(key));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(element, key);
    }
}
