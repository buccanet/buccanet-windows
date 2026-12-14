using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// The relay going away and coming back, on screen: the list says it is offline, a text waits with its clock, a
/// picture's upload shows and stops on request, then everything goes out once the relay is back, the stopped upload
/// on Retry.
/// </summary>
public sealed class OutageTests
{
    [Fact]
    public async Task RelayDownAndBack()
    {
        using var scene = await Scene.StartAsync("ou-");
        var app = scene.App;
        Relay.Stop();
        try
        {
            app.Find("connection");
            app.Shot("01-offline");
            app.Type("composer", "Sent while offline");
            app.Press(VirtualKeyShort.ENTER, "composer");
            app.WaitNamed("message", "Sent while offline", "waiting to send");
            app.Shot("02-waiting");
            app.Click("attach");
            app.Click("AttachGallery");
            app.PickFile(TestFiles.Picture(scene.Data, "offline.bmp", 70));
            app.Click("PrimaryButton");
            app.Find("upload-cancel");
            app.Shot("03-uploading");
            app.Click("upload-cancel");
            app.Find("transfer-retry");
            app.Shot("04-upload-stopped");
        }
        finally
        {
            await Relay.StartAsync();
        }
        app.WaitNamed("message", "Sent while offline", "delivered");
        app.Gone("connection");
        app.Shot("05-back");
        app.Click("transfer-retry");
        app.Gone("transfer-retry", patience: TimeSpan.FromSeconds(60));
        app.Gone("upload-cancel", patience: TimeSpan.FromSeconds(60));
        app.Shot("06-upload-done");
    }
}
