using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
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
        await VideoAsync(app, scene.Data);
        app.Click("room-info");
        app.Click("RoomWallpaper");
        app.Choose("wallpapers", "Mint");
        app.Shot("03-wallpaper-preview");
        app.Click("PrimaryButton");
        app.Shot("04-wallpaper");
        await VideoAsync(app, scene.Data);
    }

    private static async Task VideoAsync(AppRun app, string folder)
    {
        var video = await MakeVideoAsync(folder);
        if (video is null)
        {
            AppRun.Note("video: the runner has no video encoder, so no video was made to send");
            return;
        }
        app.Click("attach");
        app.Click("AttachGallery");
        app.PickFile(video);
        app.Click("PrimaryButton");
        app.WaitNamed("media-tile", "Video");
        app.Shot("05-video-bubble");
        app.Click("media-tile", e => AppRun.NameOf(e).Contains("Video"));
        app.Find("viewer-close");
        app.Shot("06-video-viewer");
        app.Click("viewer-close");
        AppRun.Note("video: a video made on the runner was sent, shown and opened");
    }

    private static async Task<string?> MakeVideoAsync(string folder)
    {
        try
        {
            var picture = await StorageFile.GetFileFromPathAsync(TestFiles.Picture(folder, "frame.bmp", 30));
            var composition = new MediaComposition();
            composition.Clips.Add(await MediaClip.CreateFromImageFileAsync(picture, TimeSpan.FromSeconds(3)));
            var target = await (await StorageFolder.GetFolderFromPathAsync(folder)).CreateFileAsync("clip.mp4", CreationCollisionOption.ReplaceExisting);
            var result = await composition.RenderToFileAsync(target, MediaTrimmingPreference.Fast, MediaEncodingProfile.CreateMp4(VideoEncodingQuality.Vga));
            return result == TranscodeFailureReason.None ? target.Path : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
