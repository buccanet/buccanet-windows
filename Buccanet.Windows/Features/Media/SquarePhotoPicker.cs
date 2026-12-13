using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Rules;
using Windows.Graphics.Imaging;

namespace Buccanet.Windows.Features.Media;

/// <summary>Picks a picture for a room or a profile, cropped to a centred square and encoded under 64 KB.</summary>
public static class SquarePhotoPicker
{
    public static async Task<byte[]?> PickAsync(ShellContext context)
    {
        var picked = await FilePickers.OpenAsync(context, Microsoft.Windows.Storage.Pickers.PickerLocationId.PicturesLibrary, [".jpg", ".jpeg", ".png", ".webp", ".bmp"], several: false);
        if (picked.FirstOrDefault() is not { } file) return null;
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
