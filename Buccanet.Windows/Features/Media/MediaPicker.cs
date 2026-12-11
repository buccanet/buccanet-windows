using Buccanet.Windows.Features.Shell;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Buccanet.Windows.Features.Media;

/// <summary>Where attachments come from: the gallery, the camera, documents, a drop or the clipboard.</summary>
public static class MediaPicker
{
    private static readonly string[] Pictures = [".jpg", ".jpeg", ".png", ".gif", ".bmp", ".heic", ".webp", ".mp4", ".mov", ".m4v", ".wmv", ".avi"];

    public static async Task<IReadOnlyList<StorageFile>> GalleryAsync(ShellContext context) =>
        await Pick(context, PickerLocationId.PicturesLibrary, Pictures);

    public static async Task<IReadOnlyList<StorageFile>> DocumentsAsync(ShellContext context) =>
        await Pick(context, PickerLocationId.DocumentsLibrary, ["*"]);

    private static async Task<IReadOnlyList<StorageFile>> Pick(ShellContext context, PickerLocationId start, string[] types)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = start, ViewMode = PickerViewMode.Thumbnail };
        foreach (var type in types) picker.FileTypeFilter.Add(type);
        InitializeWithWindow.Initialize(picker, context.WindowHandle);
        var files = await picker.PickMultipleFilesAsync();
        return files?.ToList() ?? [];
    }

    /// <summary>A photo or a video from the camera, through the system camera window.</summary>
    public static async Task<StorageFile?> CameraAsync(ShellContext context)
    {
        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(context.WindowHandle);
        var camera = new Microsoft.Windows.Media.Capture.CameraCaptureUI(windowId);
        camera.PhotoSettings.Format = Microsoft.Windows.Media.Capture.CameraCaptureUIPhotoFormat.Jpeg;
        camera.VideoSettings.Format = Microsoft.Windows.Media.Capture.CameraCaptureUIVideoFormat.Mp4;
        return await camera.CaptureFileAsync(Microsoft.Windows.Media.Capture.CameraCaptureUIMode.PhotoOrVideo);
    }

    /// <summary>The files a drop or a paste carries; a pasted picture becomes a file of its own.</summary>
    public static async Task<IReadOnlyList<StorageFile>> FromDataAsync(DataPackageView data)
    {
        if (data.Contains(StandardDataFormats.StorageItems))
        {
            var items = await data.GetStorageItemsAsync();
            return items.OfType<StorageFile>().ToList();
        }
        if (!data.Contains(StandardDataFormats.Bitmap)) return [];
        var bitmap = await data.GetBitmapAsync();
        using var source = await bitmap.OpenReadAsync();
        var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetTempPath());
        var file = await folder.CreateFileAsync("pasted.png", CreationCollisionOption.GenerateUniqueName);
        using (var target = await file.OpenAsync(FileAccessMode.ReadWrite))
        {
            await global::Windows.Storage.Streams.RandomAccessStream.CopyAsync(source, target);
        }
        return [file];
    }

    public static bool CarriesFiles(DataPackageView data) =>
        data.Contains(StandardDataFormats.StorageItems) || data.Contains(StandardDataFormats.Bitmap);
}
