namespace Buccanet.Windows.Core;

/// <summary>
/// Failures the person was told about in a sentence, kept with their detail in errors.log in the app's local state
/// folder, for whoever looks into them. Nothing leaves the device.
/// </summary>
public static class ErrorLog
{
    private static readonly object Gate = new();
    private static string? _path;

    public static void Open(string directory) => _path = Path.Combine(directory, "errors.log");

    public static void Write(Exception error)
    {
        if (_path is null) return;
        lock (Gate)
        {
            File.AppendAllText(_path, $"{DateTimeOffset.Now:O} {error}{Environment.NewLine}");
        }
    }
}
