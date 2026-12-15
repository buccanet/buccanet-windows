using System.Runtime.InteropServices.WindowsRuntime;
using Buccanet.Windows.Core;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace Buccanet.Windows.Design;

/// <summary>Images from bytes the core holds, decoded at the size they show, and the photos already decoded.</summary>
public static class Pictures
{
    /// <summary>Decoded photos of members, contacts and rooms, the most recent kept up to about 8 MB.</summary>
    private static readonly BoundedCache<ImageSource> Photos = new(8L * 1024 * 1024);
    private const long PhotoCost = 96 * 96 * 4;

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

    /// <summary>
    /// Photos being decoded, by key: the rows, the header and the sheets that ask for one photo at the same time share
    /// its one decoding. Only the UI thread reads and writes it.
    /// </summary>
    private static readonly Dictionary<string, Task<ImageSource?>> Decoding = new();

    /// <summary>A member's or contact's photo by its id, decoded once.</summary>
    public static Task<ImageSource?> Photo(Session session, string? photoId) =>
        photoId is null ? Task.FromResult<ImageSource?>(null) : Cached(photoId, async () => await session.Client.Photo(photoId));

    /// <summary>A room's photo, or the other person's photo in a direct chat.</summary>
    public static Task<ImageSource?> Room(Session session, Sdk.RoomInfo room)
    {
        if (room.Photo is { } photoId) return Cached("room:" + photoId, async () => await session.Client.RoomPhoto(room.RoomId));
        var peer = room.Peer is null ? null : room.Members.FirstOrDefault(member => member.PersonId == room.Peer);
        return Photo(session, peer?.Photo);
    }

    private static Task<ImageSource?> Cached(string key, Func<Task<byte[]?>> bytes)
    {
        if (Photos.TryGet(key, out var known)) return Task.FromResult<ImageSource?>(known);
        if (Decoding.TryGetValue(key, out var running)) return running;
        var decoding = DecodeAsync(key, bytes);
        if (!decoding.IsCompleted) Decoding[key] = decoding;
        return decoding;
    }

    private static async Task<ImageSource?> DecodeAsync(string key, Func<Task<byte[]?>> bytes)
    {
        try
        {
            var image = await FromBytes(await bytes(), 96);
            if (image is not null) Photos.Put(key, image, PhotoCost);
            TraceLog.Write($"picture: {key} {(image is null ? "not decoded" : "decoded at 96 px")}");
            return image;
        }
        finally
        {
            Decoding.Remove(key);
        }
    }
}
