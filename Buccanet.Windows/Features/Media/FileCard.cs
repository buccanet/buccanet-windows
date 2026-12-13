using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Buccanet.Windows.Features.Media;

/// <summary>A file in a bubble: its icon, name and size, the transfer's progress, and Save once it is here.</summary>
public sealed partial class FileCard : Button
{
    private readonly AttachmentView _file;
    private readonly ShellContext _context;

    public FileCard(AttachmentView file, ShellContext context)
    {
        _file = file;
        _context = context;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        MinWidth = 240;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(this, "file-card");
        var name = file.Name ?? Strings.Get("KindFile");
        var moving = file.State is TransferState.Uploading or TransferState.Downloading;
        var detail = moving
            ? Strings.Format("TransferPercent", (int)(MediaRules.Progress(file.Done, file.Total) * 100))
            : MediaRules.Size(file.Size, Strings.Culture, Strings.Get("SizeUnits").Split(','));
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new FontIcon { Glyph = file.Kind == AttachmentKind.Audio ? Glyphs.Play : Glyphs.Document, FontSize = 24 });
        var text = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = name, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = detail, Style = (Style)Application.Current.Resources["MetaTextStyle"] },
            },
        };
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        Content = grid;
        IsEnabled = file.State == TransferState.Ready;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, Strings.Format("FileCardName", name, detail));
        Click += async (_, _) => await SaveAsync();
    }

    private async Task SaveAsync()
    {
        var bytes = await _context.Session.Client.Media(_file.Id);
        if (bytes is null) return;
        var name = _file.Name ?? "file";
        var picker = new FileSavePicker { SuggestedFileName = Path.GetFileNameWithoutExtension(name), SuggestedStartLocation = PickerLocationId.Downloads };
        var extension = Path.GetExtension(name);
        picker.FileTypeChoices.Add(extension.Length > 0 ? extension.TrimStart('.').ToUpperInvariant() : Strings.Get("KindFile"), [extension.Length > 0 ? extension : ".bin"]);
        InitializeWithWindow.Initialize(picker, _context.WindowHandle);
        var target = await picker.PickSaveFileAsync();
        if (target is null) return;
        await File.WriteAllBytesAsync(target.Path, bytes);
    }
}
