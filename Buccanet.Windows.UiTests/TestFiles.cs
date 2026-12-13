namespace Buccanet.Windows.UiTests;

/// <summary>Files the walk attaches: a small picture written as a BMP, and a text document.</summary>
public static class TestFiles
{
    public static string Picture(string folder)
    {
        const int width = 320;
        const int height = 200;
        var path = Path.Combine(folder, "sunset.bmp");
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
                file.Write((byte)(80 + y / 2));
                file.Write((byte)(60 + x / 4));
                file.Write((byte)(200 - y / 3));
            }
        }
        return path;
    }

    public static string Document(string folder)
    {
        var path = Path.Combine(folder, "launch-notes.txt");
        File.WriteAllText(path, "Launch notes for the walk through.");
        return path;
    }
}
