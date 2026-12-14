namespace Buccanet.Windows.UiTests;

/// <summary>Files the walk attaches: pictures written as BMP, small or large and grainy, and a text document.</summary>
public static class TestFiles
{
    /// <summary>A one pixel PNG, the smallest picture a room photo accepts.</summary>
    public static readonly byte[] Pixel = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    public static string Picture(string folder, string name = "sunset.bmp", int shift = 0) => Picture(folder, name, shift, 320, 200, grain: 0);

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
