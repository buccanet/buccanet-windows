using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Rules;
using Windows.Graphics.Imaging;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Buccanet.Windows.Features.Media;

/// <summary>Picks a picture for a room, cropped to a centred square and encoded under 64 KB.</summary>
public static class RoomPhotoPicker
{
    public static async Task<byte[]?> PickAsync(ShellContext context)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.PicturesLibrary, ViewMode = PickerViewMode.Thumbnail };
        foreach (var type in new[] { ".jpg", ".jpeg", ".png", ".webp", ".bmp" }) picker.FileTypeFilter.Add(type);
        InitializeWithWindow.Initialize(picker, context.WindowHandle);
        if (await picker.PickSingleFileAsync() is not { } file) return null;
        using var source = await file.OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(source);
        var square = ImageEdits.None with { Crop = UnitRect.CentredSquare(decoder.OrientedPixelWidth, decoder.OrientedPixelHeight) };
        foreach (var side in new[] { MediaRules.RoomPhotoSide, 384, 256 })
        {
            var (jpeg, _, _, _) = await MediaPreparation.EncodePicture(source, square, side);
            if (jpeg.Length <= MediaRules.RoomPhotoBytes) return jpeg;
        }
        return null;
    }
}
