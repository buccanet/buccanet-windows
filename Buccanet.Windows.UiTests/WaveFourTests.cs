using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>Wave 4 on screen: an album of several pictures and a room wallpaper. Videos need codecs the runner may lack.</summary>
public sealed class WaveFourTests
{
    [Fact]
    public async Task Media()
    {
        using var scene = await Scene.StartAsync("w4-");
        var app = scene.App;
        var pictures = TestFiles.Pictures(scene.Data, 3);
        app.Click("attach");
        app.Click("AttachGallery");
        app.PickFiles(pictures);
        app.Shot("01-preview-three");
        app.Click("PrimaryButton");
        app.Find("message", e => e.FindAllDescendants(cf => cf.ByAutomationId("media-tile")).Length == 3);
        app.Shot("02-album");
        app.Click("room-info");
        app.Click("RoomWallpaper");
        app.Choose("wallpapers", "Mint");
        app.Shot("03-wallpaper-preview");
        app.Click("PrimaryButton");
        app.Shot("04-wallpaper");
    }
}
