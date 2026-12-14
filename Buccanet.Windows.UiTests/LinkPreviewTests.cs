using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Link previews on screen (074): with previews turned on in Settings, a link typed in the field shows the page's
/// title before sending, and the sent message carries the card.
/// </summary>
public sealed class LinkPreviewTests
{
    [Fact]
    public async Task APreviewedLink()
    {
        using var page = new LocalPage("The launch page", "Everything about the launch");
        using var scene = await Scene.StartAsync("lp-");
        var app = scene.App;
        app.Click("more");
        app.Click("menu-settings");
        app.Click("settings-link-previews");
        app.Click("CloseButton");
        app.Type("composer", $"Read {page.Url}");
        app.WaitNamed("link-preview", "The launch page");
        app.Shot("01-preview-in-field");
        app.Press(VirtualKeyShort.ENTER, "composer");
        var sent = app.WaitNamed("message", "Read");
        Assert.NotNull(sent.FindFirstDescendant(cf => cf.ByAutomationId("link-card")));
        app.Shot("02-preview-sent");
    }
}
