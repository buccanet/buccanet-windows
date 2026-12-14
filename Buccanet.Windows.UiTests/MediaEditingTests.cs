using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Wave 4 editing and viewing on screen: a caption for each picture sending separate messages, a drawing that shows
/// and undoes, a turned picture arriving upright as turned, the viewer zooming on a double click and closing with
/// Escape, and HD sending a large picture larger.
/// </summary>
public sealed class MediaEditingTests
{
    [Fact]
    public async Task EditingAndViewing()
    {
        using var scene = await Scene.StartAsync("me-");
        var app = scene.App;
        CaptionsPerItem(app, scene.Data);
        DrawAndTurn(app, scene.Data);
        Viewer(app);
        await HdAsync(app, scene);
    }

    /// <summary>A large picture goes out at the standard size, then with HD at the larger one, as Grace receives them.</summary>
    private static async Task HdAsync(AppRun app, Scene scene)
    {
        var large = TestFiles.LargePicture(scene.Data, "large.bmp");
        var before = await scene.Grace.PictureCountAsync(scene.RoomId);
        OpenGallery(app, [large]);
        app.Click("PrimaryButton");
        var standard = await scene.Grace.PictureAsync(scene.RoomId, before + 1);
        OpenGallery(app, [large]);
        app.Click("media-hd");
        app.Shot("07-hd");
        app.Click("PrimaryButton");
        var hd = await scene.Grace.PictureAsync(scene.RoomId, before + 2);
        AppRun.Note($"hd: a 4000 by 3000 picture went out {standard.Width} by {standard.Height}, and {hd.Width} by {hd.Height} with HD");
        Assert.True(Math.Max(standard.Width, standard.Height) <= 1600);
        Assert.True(Math.Max(hd.Width, hd.Height) > 1600);
    }

    private static void OpenGallery(AppRun app, IReadOnlyList<string> files)
    {
        app.Click("attach");
        app.Click("AttachGallery");
        if (files.Count == 1) app.PickFile(files[0]);
        else app.PickFiles(files);
        app.Find("media-caption");
    }

    /// <summary>Two pictures with a caption each go out as two messages, each with its own caption.</summary>
    private static void CaptionsPerItem(AppRun app, string folder)
    {
        OpenGallery(app, TestFiles.Pictures(folder, 2));
        app.Type("media-caption", "The first view");
        app.Click("MediaItem-2");
        app.Type("media-caption", "The second view");
        app.Click("MediaItem-1");
        Assert.Equal("The first view", app.Value("media-caption"));
        app.Shot("01-captions");
        app.Click("PrimaryButton");
        app.WaitNamed("message", "The first view");
        app.WaitNamed("message", "The second view");
        app.Shot("02-captions-sent");
    }

    /// <summary>
    /// A stroke drawn on the picture shows and Undo takes it away; turned a quarter, the wide picture goes out tall.
    /// </summary>
    private static void DrawAndTurn(AppRun app, string folder)
    {
        OpenGallery(app, [TestFiles.Picture(folder, "turn.bmp", 40)]);
        var before = app.Pixels("media-editor");
        app.Click("MediaDraw");
        app.Drag("media-editor", (0.2, 0.5), (0.8, 0.5));
        app.Shot("03a-after-drag");
        Assert.True(Retry.WhileFalse(() => app.Pixels("media-editor") != before, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(250)).Result);
        app.Shot("03-drawn");
        app.Click("MediaUndo");
        Assert.True(Retry.WhileFalse(() => app.Pixels("media-editor") == before, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(250)).Result);
        app.Click("MediaRotate");
        app.Shot("04-turned");
        app.Click("PrimaryButton");
        var tall = Retry.WhileNull(
            () => app.Window.FindAllDescendants(cf => cf.ByAutomationId("media-tile")).LastOrDefault(tile => tile.BoundingRectangle.Height > tile.BoundingRectangle.Width),
            TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(250)).Result;
        Assert.NotNull(tall);
        app.Shot("05-turned-sent");
    }

    /// <summary>How much of the picture's width the viewer shows, in percent: below 100 once zoomed in.</summary>
    private static double ShownShare(AppRun app) => app.Find("viewer-zoom").Patterns.Scroll.Pattern.HorizontalViewSize.Value;

    /// <summary>A double click zooms the picture in the viewer; Escape closes it.</summary>
    private static void Viewer(AppRun app)
    {
        app.Click("media-tile");
        app.Find("viewer-image");
        Assert.Equal(100, ShownShare(app));
        app.DoubleClick("viewer-image");
        Assert.True(Retry.WhileFalse(() => ShownShare(app) < 70, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result);
        app.Shot("06-zoomed");
        app.Press(VirtualKeyShort.ESCAPE);
        app.Gone("viewer-close");
    }
}
