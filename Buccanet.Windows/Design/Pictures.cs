using System.Runtime.InteropServices.WindowsRuntime;
using Buccanet.Windows.Core;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace Buccanet.Windows.Design;

/// <summary>Images from bytes the core holds, decoded at the size they show, and the photos already decoded.</summary>
public static class Pictures
{
    private static readonly Dictionary<string, ImageSource> Photos = new();

    public static async Task<ImageSource?> FromBytes(byte[]? bytes, int decodeWidth = 0)
    {
        if (bytes is null || bytes.Length == 0) return null;
        var image = new BitmapImage();
        if (decodeWidth > 0) image.DecodePixelWidth = decodeWidth;
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(bytes.AsBuffer());
        stream.Seek(0);
        try
        {
            await image.SetSourceAsync(stream);
        }
        catch (Exception)
        {
            return null;
        }
        return image;
    }

    /// <summary>A member's or contact's photo by its id, decoded once.</summary>
    public static async Task<ImageSource?> Photo(Session session, string? photoId)
    {
        if (photoId is null) return null;
        if (Photos.TryGetValue(photoId, out var known)) return known;
        var image = await FromBytes(await session.Client.Photo(photoId), 96);
        if (image is not null) Photos[photoId] = image;
        return image;
    }

    /// <summary>A room's photo, or the other person's photo in a direct chat.</summary>
    public static async Task<ImageSource?> Room(Session session, Sdk.RoomInfo room)
    {
        if (room.Photo is { } photoId)
        {
            var key = "room:" + photoId;
            if (Photos.TryGetValue(key, out var known)) return known;
            var image = await FromBytes(await session.Client.RoomPhoto(room.RoomId), 96);
            if (image is not null) Photos[key] = image;
            return image;
        }
        var peer = room.Peer is null ? null : room.Members.FirstOrDefault(member => member.PersonId == room.Peer);
        return await Photo(session, peer?.Photo);
    }
}
