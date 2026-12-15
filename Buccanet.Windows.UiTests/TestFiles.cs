namespace Buccanet.Windows.UiTests;

/// <summary>Files the walk attaches: pictures written as BMP, small or large and grainy, and a text document.</summary>
public static class TestFiles
{
    /// <summary>A one pixel PNG, the smallest picture a room photo accepts.</summary>
    public static readonly byte[] Pixel = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    public static string Picture(string folder, string name = "sunset.bmp", int shift = 0) => Picture(folder, name, shift, 320, 200, grain: 0);

    /// <summary>A square photo of 96 px as a PNG, the kind a profile photo is, from the gradient of the pictures.</summary>
    public static async Task<byte[]> PhotoAsync(string folder)
    {
        var bitmap = await global::Windows.Storage.StorageFile.GetFileFromPathAsync(Picture(folder, "photo.bmp", 90, 96, 96, grain: 0));
        using var source = await bitmap.OpenReadAsync();
        var decoder = await global::Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(source);
        using var pixels = await decoder.GetSoftwareBitmapAsync();
        using var target = new global::Windows.Storage.Streams.InMemoryRandomAccessStream();
        var encoder = await global::Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(global::Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, target);
        encoder.SetSoftwareBitmap(pixels);
        await encoder.FlushAsync();
        var bytes = new byte[target.Size];
        using var reader = new global::Windows.Storage.Streams.DataReader(target.GetInputStreamAt(0));
        await reader.LoadAsync((uint)target.Size);
        reader.ReadBytes(bytes);
        return bytes;
    }

    /// <summary>A large picture with grain, so it does not shrink to nothing when encoded, to tell HD from standard.</summary>
    public static string LargePicture(string folder, string name) => Picture(folder, name, 30, 4000, 3000, grain: 24);

    private static string Picture(string folder, string name, int shift, int width, int height, int grain)
    {
        var path = Path.Combine(folder, name);
        var random = new Random(7);
        using var file = new BinaryWriter(File.Create(path));
        var row = width * 3;
        file.Write((byte)'B');
        file.Write((byte)'M');
        file.Write(54 + row * height);
        file.Write(0);
        file.Write(54);
        file.Write(40);
        file.Write(width);
        file.Write(height);
        file.Write((short)1);
        file.Write((short)24);
        file.Write(0);
        file.Write(row * height);
        file.Write(2835);
        file.Write(2835);
        file.Write(0);
        file.Write(0);
        var line = new byte[row];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var noise = grain == 0 ? 0 : random.Next(-grain, grain);
                line[x * 3] = Channel((80 + y * 100 / height + shift) % 256 + noise);
                line[x * 3 + 1] = Channel(60 + x * 80 / width + noise);
                line[x * 3 + 2] = Channel(200 - y * 66 / height + noise);
            }
            file.Write(line);
        }
        return path;
    }

    private static byte Channel(int value) => (byte)Math.Clamp(value, 0, 255);

    /// <summary>
    /// Three seconds of a voice like tone in 16 bit mono PCM, its loudness rising and falling as speech does, for the
    /// app to record from in place of a microphone.
    /// </summary>
    public static string Voice(string folder)
    {
        const int rate = 48_000;
        const int samples = rate * 3;
        var path = Path.Combine(folder, "voice.wav");
        using var file = new BinaryWriter(File.Create(path));
        file.Write("RIFF"u8);
        file.Write(36 + samples * 2);
        file.Write("WAVEfmt "u8);
        file.Write(16);
        file.Write((short)1);
        file.Write((short)1);
        file.Write(rate);
        file.Write(rate * 2);
        file.Write((short)2);
        file.Write((short)16);
        file.Write("data"u8);
        file.Write(samples * 2);
        for (var i = 0; i < samples; i++)
        {
            var time = (double)i / rate;
            var loudness = 0.2 + 0.6 * Math.Abs(Math.Sin(Math.PI * 2 * time));
            file.Write((short)(Math.Sin(2 * Math.PI * 220 * time) * loudness * short.MaxValue));
        }
        return path;
    }

    /// <summary>Several pictures of different colours, for an album.</summary>
    public static string[] Pictures(string folder, int count) =>
        Enumerable.Range(1, count).Select(i => Picture(folder, $"album-{i}.bmp", i * 60)).ToArray();

    public static string Document(string folder)
    {
        var path = Path.Combine(folder, "launch-notes.txt");
        File.WriteAllText(path, "Launch notes for the walk through.");
        return path;
    }
}
