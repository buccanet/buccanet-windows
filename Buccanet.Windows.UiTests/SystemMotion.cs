using System.Runtime.InteropServices;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Windows' own choice to animate inside windows, which the app follows. A walk that watches the app's movement turns
/// it on for its run, as a person who keeps the default does, and gives the runner its own choice back after.
/// </summary>
public sealed class SystemMotion : IDisposable
{
    private const uint GetClientAreaAnimation = 0x1042;
    private const uint SetClientAreaAnimation = 0x1043;
    private const uint SendChange = 0x2;
    private readonly bool _before;

    private SystemMotion(bool before) => _before = before;

    public static SystemMotion TurnOn()
    {
        var before = false;
        SystemParametersInfo(GetClientAreaAnimation, 0, ref before, 0);
        Set(true);
        return new SystemMotion(before);
    }

    public void Dispose() => Set(_before);

    private static void Set(bool on)
    {
        if (!SystemParametersInfo(SetClientAreaAnimation, 0, (IntPtr)(on ? 1 : 0), SendChange))
        {
            throw new InvalidOperationException($"client area animation: {Marshal.GetLastWin32Error()}");
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, IntPtr value, uint winIni);
}
