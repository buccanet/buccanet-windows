using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// The relay going away and coming back, on screen: the list says it is offline, a text waits with its clock, a
/// picture's upload shows and stops on request, then everything goes out once the relay is back, the stopped upload
/// on Retry. A room the person is removed from while offline hands back the text that waited there.
/// </summary>
public sealed class OutageTests
{
    private const int SecondPort = 8760;

    [Fact]
    public async Task RelayDownAndBack()
    {
        using var scene = await Scene.StartAsync("ou-");
        var app = scene.App;
        await WaitingTextAsync(app);
        await RemovedWhileOfflineAsync(app);
        await StoppedUploadAsync(app, scene.Data);
    }

    /// <summary>Offline, the list says so and a text waits with its clock; back online, it goes and is delivered.</summary>
    private static async Task WaitingTextAsync(AppRun app)
    {
        Relay.Stop();
        try
        {
            app.Find("connection");
            app.Shot("01-offline");
            app.Type("composer", "Sent while offline");
            app.Press(VirtualKeyShort.ENTER, "composer");
            app.WaitNamed("message", "Sent while offline", "waiting to send");
            app.Shot("02-waiting");
        }
        finally
        {
            await Relay.StartAsync();
        }
        app.WaitNamed("message", "Sent while offline", "delivered");
        app.Gone("connection");
        app.Shot("03-back");
    }

    /// <summary>
    /// Offline, a picture's upload shows with Stop sending; stopped, it offers Retry, and back online Retry sends it.
    /// </summary>
    private static async Task StoppedUploadAsync(AppRun app, string folder)
    {
        Relay.Stop();
        try
        {
            app.Click("attach");
            app.Click("AttachGallery");
            app.PickFile(TestFiles.Picture(folder, "offline.bmp", 70));
            app.Click("PrimaryButton");
            app.Find("upload-cancel");
            app.Shot("09-uploading");
            app.Click("upload-cancel");
            app.Find("transfer-retry");
            app.Shot("10-upload-stopped");
        }
        finally
        {
            await Relay.StartAsync();
        }
        app.Click("transfer-retry");
        app.Gone("transfer-retry", patience: TimeSpan.FromSeconds(60));
        app.Gone("upload-cancel", patience: TimeSpan.FromSeconds(60));
        app.Shot("11-upload-done");
    }

    /// <summary>
    /// Rosa, on a second relay over the same database, removes the person from her room while the person's relay is
    /// down and a text waits there. Back online, the person learns of it with the count of texts not sent, and Copy
    /// gives them back.
    /// </summary>
    private static async Task RemovedWhileOfflineAsync(AppRun app)
    {
        using var second = await Relay.StartSecondAsync(SecondPort);
        try
        {
            var rosa = await SecondDevice.CreateAsync("Rosa Parks", $"http://127.0.0.1:{SecondPort}");
            var room = await rosa.Client.CreateRoom("Short stay", Buccanet.Sdk.BuccanetFfiMethods.DefaultRoomPolicy());
            var link = await rosa.Client.CreateInvite(room.RoomId);
            app.Click("join");
            app.Type("join-link", link);
            app.WaitNamed("join-name", "Short stay");
            app.Click("PrimaryButton");
            await rosa.ApproveAllAsync(room.RoomId);
            app.Select("room", e => AppRun.NameOf(e).Contains("Short stay"));
            app.WaitNamed("room-title", "Short stay");
            var ada = await rosa.DeviceIdAsync(room.RoomId, "Ada Lovelace");
            Relay.Stop();
            try
            {
                app.Type("composer", "Left unsent");
                app.Press(VirtualKeyShort.ENTER, "composer");
                app.WaitNamed("message", "Left unsent", "waiting to send");
                await rosa.Client.RemoveMember(room.RoomId, ada);
            }
            finally
            {
                await Relay.StartAsync();
            }
            app.WaitText("no longer in Short stay", "1 message");
            app.Shot("07-unsent");
            app.Click("unsent-copy");
            Steps.OpenRoom(app);
            app.Type("composer", "");
            app.Find("composer").Focus();
            app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_V);
            Assert.Contains("Left unsent", app.Value("composer"));
            app.Shot("08-unsent-pasted");
            app.Type("composer", "");
        }
        finally
        {
            second.Kill();
        }
    }
}
