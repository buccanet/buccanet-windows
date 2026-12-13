namespace Buccanet.Windows.Core;

/// <summary>
/// Decisions the app took that a person or a test may need to follow afterwards, such as the place it kept when the
/// app closed and the place it resumed at launch, kept in trace.log in the app's local state folder. Nothing leaves
/// the device.
/// </summary>
public static class TraceLog
{
    private static readonly object Gate = new();
    private static string? _path;

    public static void Open(string directory) => _path = Path.Combine(directory, "trace.log");

    public static void Write(string line)
    {
        if (_path is null) return;
        lock (Gate)
        {
            File.AppendAllText(_path, $"{DateTimeOffset.Now:O} {line}{Environment.NewLine}");
        }
    }
}
