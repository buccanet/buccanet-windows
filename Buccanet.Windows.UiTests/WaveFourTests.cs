using FlaUI.Core.Tools;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Wave 4 on screen: an album of several pictures, the media shared in the room, and a room wallpaper. Videos need
/// codecs the runner may lack.
/// </summary>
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
        SharedMedia(app);
        app.Click("room-info");
        app.Click("RoomWallpaper");
        app.Choose("wallpapers", "Mint");
        app.Shot("03-wallpaper-preview");
        app.Click("PrimaryButton");
        app.Shot("04-wallpaper");
        await VideoAsync(app, scene.Data);
    }

    /// <summary>Room details gather the pictures shared in the room; one opens in the viewer.</summary>
    private static void SharedMedia(AppRun app)
    {
        app.Click("room-info");
        app.Find("shared-Media");
        Assert.True(Retry.WhileFalse(() => app.Count("shared-media") >= 3, TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(250)).Result);
        app.Shot("02b-shared-media");
        app.Click("shared-media");
        app.Find("viewer-close");
        app.Click("viewer-close");
        app.Gone("viewer-close");
        app.Click("CloseButton");
        app.Gone("shared-Media");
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
        var from = app.TraceLines().Length;
        app.Click("PlayPauseButton");
        Assert.True(Retry.WhileFalse(() => app.TraceLines().Skip(from).Any(line => line.Contains("viewer: video Playing")),
            TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(200)).Result, "The video did not play: " + string.Join(" | ", app.TraceLines().Skip(from)));
        Thread.Sleep(1500);
        app.Shot("06-video-viewer");
        app.Click("PlayPauseButton");
        var paused = Retry.WhileNull(() => app.TraceLines().Skip(from).LastOrDefault(line => line.Contains("viewer: video Paused at")),
            TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(200)).Result ?? throw new InvalidOperationException("The video did not pause.");
        var at = double.Parse(paused[(paused.IndexOf(" at ", StringComparison.Ordinal) + 4)..].Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(at >= 0.5, $"The video stood at {at} s after playing.");
        app.Click("viewer-close");
        AppRun.Note($"video: a video made on the runner was sent, shown, opened and played to {at} s");
    }

    private static async Task<string?> MakeVideoAsync(string folder)
    {
        try
        {
            var picture = await StorageFile.GetFileFromPathAsync(TestFiles.Picture(folder, "frame.bmp", 30));
            var composition = new MediaComposition();
            composition.Clips.Add(await MediaClip.CreateFromImageFileAsync(picture, TimeSpan.FromSeconds(3)));
            var target = await (await StorageFolder.GetFolderFromPathAsync(folder)).CreateFileAsync("clip.mp4", CreationCollisionOption.ReplaceExisting);
            // A video without sound, as a screen recording may be: the runner has no audio output to play sound to.
            var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.Vga);
            profile.Audio = null;
            var result = await composition.RenderToFileAsync(target, MediaTrimmingPreference.Fast, profile);
            return result == TranscodeFailureReason.None ? target.Path : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
