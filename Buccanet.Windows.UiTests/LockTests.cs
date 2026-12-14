using FlaUI.Core.AutomationElements;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// A locked room on screen, with Windows Hello's answer given at launch since the runner has no Hello: verified, the
/// room locks and opens again; failed, it stays closed and the person reads why; canceled, it stays closed quietly.
/// </summary>
public sealed class LockTests
{
    private static bool IsRoom(AutomationElement e) => AppRun.NameOf(e).Contains(Steps.Room);

    private static IReadOnlyDictionary<string, string> Hello(string answer) => new Dictionary<string, string> { ["BUCCANET_HELLO"] = answer };

    [Fact]
    public async Task LockedRoom()
    {
        string data;
        using (var scene = await Scene.StartAsync("lk-", _ => Hello("verified")))
        {
            var app = scene.App;
            data = scene.Data;
            Steps.CreateGroup(app, "Other room");
            app.ContextMenuOnItem("room", IsRoom);
            app.Click("LockRoom");
            app.WaitNamed("room", Steps.Room, "locked");
            app.WaitNamed("room-preview", "Locked");
            app.Shot("01-locked");
            app.Select("room", IsRoom);
            app.WaitNamed("room-title", Steps.Room);
            app.Shot("02-opened-after-hello");
        }
        Refused(data, "failed", "03-hello-failed", notice: true);
        Refused(data, "canceled", "04-hello-canceled", notice: false);
    }

    /// <summary>Launched again with Hello saying no, the locked room does not open; a failure is worded, a cancel is not.</summary>
    private static void Refused(string data, string answer, string shot, bool notice)
    {
        using var app = AppRun.Start(data, "Light", "en-US", Hello(answer));
        app.Prefix = "lk-";
        app.Select("room", e => AppRun.NameOf(e).Contains("Other room"));
        app.WaitNamed("room-title", "Other room");
        app.Select("room", IsRoom);
        Thread.Sleep(1500);
        app.WaitNamed("room-title", "Other room");
        var said = app.TryWait("notice", e => e.FindAllDescendants().Any(d => AppRun.NameOf(d).Contains("didn’t confirm")), TimeSpan.FromSeconds(3));
        Assert.Equal(notice, said is not null);
        app.Shot(shot);
    }
}
