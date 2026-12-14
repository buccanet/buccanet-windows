using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// A notice under the window's content on screen: in a room whose newest message is near the bottom, the notice takes
/// its own row and the message stays in view above it.
/// </summary>
public sealed class NoticeTests
{
    [Fact]
    public async Task ANoticeLeavesTheNewestMessageInView()
    {
        using var scene = await Scene.StartAsync("nt-");
        var app = scene.App;
        app.Click("invite");
        app.Click("PrimaryButton");
        var notice = app.Find("notice", e => e.FindAllDescendants().Any(d => AppRun.NameOf(d).Contains("copied")));
        var newest = app.WaitNamed("message", "Hello from Windows");
        Assert.False(newest.IsOffscreen);
        Assert.True(newest.BoundingRectangle.Bottom <= notice.BoundingRectangle.Top, "The notice covers the newest message.");
        var composer = app.Find("composer");
        Assert.True(composer.BoundingRectangle.Bottom <= notice.BoundingRectangle.Top, "The notice covers the composer.");
        app.Shot("01-notice-below");
    }
}
