using System.Diagnostics;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Wave 6 budgets measured on the runner's screen (293): a sent message shows before the relay answers, a room opens
/// on what the device holds, and a burst from another person keeps the room responsive. Each time goes in
/// outcomes.txt beside its budget, which is set for a shared CI machine.
/// </summary>
public sealed class PerformanceTests
{
    private static readonly TimeSpan SendBudget = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan OpenBudget = TimeSpan.FromMilliseconds(2500);
    private static readonly TimeSpan BurstBudget = TimeSpan.FromSeconds(20);

    [Fact]
    public async Task Budgets()
    {
        using var scene = await Scene.StartAsync("pf-");
        var app = scene.App;
        Steps.CreateGroup(app, "Other room");
        app.Select("room", e => AppRun.NameOf(e).Contains(Steps.Room));
        app.WaitNamed("room-title", Steps.Room);
        var send = Timed(() =>
        {
            app.Type("composer", "Timed message");
            app.Press(VirtualKeyShort.ENTER, "composer");
            app.WaitNamed("message", "Timed message");
        });
        var open = Timed(() =>
        {
            app.Select("room", e => AppRun.NameOf(e).Contains("Other room"));
            app.WaitNamed("room-title", "Other room");
            app.Select("room", e => AppRun.NameOf(e).Contains(Steps.Room));
            app.WaitNamed("message", "Timed message");
        });
        var watch = Stopwatch.StartNew();
        for (var i = 1; i <= 40; i++) await scene.Grace.Client.QueueText(scene.RoomId, $"Burst {i}");
        app.WaitNamed("message", "Burst 40");
        app.Type("composer", "Still answering");
        Assert.Equal("Still answering", app.Value("composer"));
        var burst = watch.Elapsed;
        app.Shot("01-budgets");
        AppRun.Note($"budget: a sent message showed in {send.TotalMilliseconds:0} ms (budget {SendBudget.TotalMilliseconds:0} ms)");
        AppRun.Note($"budget: a room opened on its messages in {open.TotalMilliseconds:0} ms for two opens (budget {OpenBudget.TotalMilliseconds:0} ms)");
        AppRun.Note($"budget: forty messages from Grace showed and the field still answered in {burst.TotalSeconds:0.0} s (budget {BurstBudget.TotalSeconds:0} s)");
        Assert.True(send < SendBudget);
        Assert.True(open < OpenBudget);
        Assert.True(burst < BurstBudget);
    }

    private static TimeSpan Timed(Action step)
    {
        var watch = Stopwatch.StartNew();
        step();
        return watch.Elapsed;
    }
}
