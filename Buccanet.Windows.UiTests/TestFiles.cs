namespace Buccanet.Windows.UiTests;

/// <summary>Files the walk attaches: a small picture written as a BMP, and a text document.</summary>
public static class TestFiles
{
    /// <summary>A one pixel PNG, the smallest picture a room photo accepts.</summary>
    public static readonly byte[] Pixel = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    public static string Picture(string folder, string name = "sunset.bmp", int shift = 0)
    {
        const int width = 320;
        const int height = 200;
        var path = Path.Combine(folder, name);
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
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                file.Write((byte)((80 + y / 2 + shift) % 256));
                file.Write((byte)(60 + x / 4));
                file.Write((byte)(200 - y / 3));
            }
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
