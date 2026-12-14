using Buccanet.Sdk;

namespace Buccanet.Windows.Core;

/// <summary>
/// This device's own requests to join rooms, waiting for an admin. Read from the core when the device opens and again
/// whenever a request starts, a room arrives or a request is turned down, so they survive a restart.
/// </summary>
public sealed partial class Session
{
    public IReadOnlyList<JoinPending> Waiting { get; private set; } = [];

    public event Action? WaitingChanged;

    private async Task ReloadWaitingAsync()
    {
        var waiting = await Client.WaitingJoins();
        _onUi(() =>
        {
            Waiting = waiting;
            WaitingChanged?.Invoke();
        });
    }
}
