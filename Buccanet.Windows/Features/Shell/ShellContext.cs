using Buccanet.Windows.Core;

namespace Buccanet.Windows.Features.Shell;

/// <summary>What every view of the window shares: the device's session, the window's handle for system pickers and
/// Windows Hello, and the bar that tells the person something.</summary>
public sealed record ShellContext(Session Session, IntPtr WindowHandle, Action<string> ShowNotice);
