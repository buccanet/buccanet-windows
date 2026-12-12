using System.IO;
using System.Security.Cryptography;

namespace Buccanet.Windows.Core;

/// <summary>
/// The app's local state folder. The device blob holds the MLS keys: it is sealed with DPAPI, readable by this Windows
/// user only. Attachments live beside it in <see cref="MediaDirectory"/>, a folder the core fills.
/// </summary>
public sealed class SecureStore
{
    private static readonly byte[] Entropy = "chat.buccanet.device"u8.ToArray();
    private readonly string _path;
    private readonly object _gate = new();

    public SecureStore(string directory)
    {
        Directory = directory;
        System.IO.Directory.CreateDirectory(directory);
        _path = Path.Combine(directory, "device.bin");
        MediaDirectory = Path.Combine(directory, "media");
        System.IO.Directory.CreateDirectory(MediaDirectory);
    }

    /// <summary>The app's local state folder, where the device and the app's own settings live.</summary>
    public string Directory { get; }

    public string MediaDirectory { get; }

    /// <summary>The local state folder: BUCCANET_DATA when set, for a second profile or a test, else LocalAppData\Buccanet.</summary>
    public static SecureStore Default() =>
        new(Environment.GetEnvironmentVariable("BUCCANET_DATA") is { Length: > 0 } folder
            ? folder
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Buccanet"));

    public void Save(byte[] state)
    {
        lock (_gate)
        {
            var sealedBytes = ProtectedData.Protect(state, Entropy, DataProtectionScope.CurrentUser);
            var tmp = _path + ".tmp";
            File.WriteAllBytes(tmp, sealedBytes);
            File.Move(tmp, _path, overwrite: true);
        }
    }

    public byte[]? Load()
    {
        lock (_gate)
        {
            return File.Exists(_path) ? ProtectedData.Unprotect(File.ReadAllBytes(_path), Entropy, DataProtectionScope.CurrentUser) : null;
        }
    }
}
