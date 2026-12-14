using System.Diagnostics;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// The relay the walks talk to, which the outage walk takes down and brings back. The workflow starts it and names its
/// process and executable; a relay started here takes the same environment, which the test process inherited.
/// </summary>
public static class Relay
{
    private static Process? _started;

    private static string Env(string name) =>
        Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"{name} names the relay the walks may restart.");

    public static void Stop()
    {
        using var process = _started ?? Process.GetProcessById(int.Parse(Env("BUCCANET_RELAY_PID")));
        process.Kill();
        process.WaitForExit(10_000);
        _started = null;
    }

    public static async Task StartAsync()
    {
        _started = Process.Start(new ProcessStartInfo(Env("BUCCANET_RELAY_EXE")) { UseShellExecute = false, CreateNoWindow = true });
        await ReadyAsync(SecondDevice.Relay);
    }

    /// <summary>
    /// A second relay on another port over the same database, for a device that must act while the person's relay
    /// is down; the caller stops it.
    /// </summary>
    public static async Task<Process> StartSecondAsync(int port)
    {
        var start = new ProcessStartInfo(Env("BUCCANET_RELAY_EXE")) { UseShellExecute = false, CreateNoWindow = true };
        start.Environment["PORT"] = port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var process = Process.Start(start) ?? throw new InvalidOperationException("The second relay did not start.");
        await ReadyAsync($"http://127.0.0.1:{port}");
        return process;
    }

    private static async Task ReadyAsync(string relay)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        for (var attempt = 0; attempt < 30; attempt++)
        {
            try
            {
                if (await http.GetStringAsync(relay + "/healthz") == "ok") return;
            }
            catch (HttpRequestException)
            {
                // Not listening yet.
            }
            catch (TaskCanceledException)
            {
                // Not answering yet.
            }
            await Task.Delay(1000);
        }
        throw new TimeoutException("The relay did not answer ok within 30 seconds.");
    }
}
