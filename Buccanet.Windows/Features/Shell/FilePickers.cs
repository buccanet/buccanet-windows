using Microsoft.Windows.Storage.Pickers;
using Windows.Storage;

namespace Buccanet.Windows.Features.Shell;

/// <summary>
/// The system's open and save dialogs through the Windows App SDK pickers, which belong to this window and work in a
/// desktop app as it runs, unpackaged or elevated.
/// </summary>
public static class FilePickers
{
    public static async Task<IReadOnlyList<StorageFile>> OpenAsync(ShellContext context, PickerLocationId start, IEnumerable<string> types, bool several)
    {
        var picker = new FileOpenPicker(Window(context)) { SuggestedStartLocation = start, ViewMode = PickerViewMode.Thumbnail };
        foreach (var type in types) picker.FileTypeFilter.Add(type);
        var paths = several
            ? (await picker.PickMultipleFilesAsync()).Select(result => result.Path).ToList()
            : (await picker.PickSingleFileAsync()) is { } one ? [one.Path] : [];
        var files = new List<StorageFile>();
        foreach (var path in paths) files.Add(await StorageFile.GetFileFromPathAsync(path));
        return files;
    }

    /// <summary>Asks where to save bytes under a suggested name, and writes them there.</summary>
    public static async Task SaveAsync(ShellContext context, string suggestedName, string extension, string typeLabel, byte[] bytes)
    {
        var picker = new FileSavePicker(Window(context)) { SuggestedFileName = suggestedName, DefaultFileExtension = extension };
        picker.FileTypeChoices.Add(typeLabel, [extension]);
        if (await picker.PickSaveFileAsync() is { } target) await File.WriteAllBytesAsync(target.Path, bytes);
    }

    private static Microsoft.UI.WindowId Window(ShellContext context) => Microsoft.UI.Win32Interop.GetWindowIdFromWindow(context.WindowHandle);
}
