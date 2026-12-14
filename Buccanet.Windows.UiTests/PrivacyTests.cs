using FlaUI.Core.Tools;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Privacy audiences on screen (277): each audience for online status and the profile photo sticks once saved, and a
/// photo shown to contacts reaches Grace, a contact, and not Hedy, who is not one.
/// </summary>
public sealed class PrivacyTests
{
    private static readonly string[] Audiences = ["nobody", "contacts", "everyone"];

    [Fact]
    public async Task AudiencesAndPhoto()
    {
        using var scene = await Scene.StartAsync("pv-");
        var app = scene.App;
        AddGraceAsContact(app);
        Steps.OpenRoom(app);
        await PhotoForContactsAsync(app, scene);
        foreach (var audience in Audiences) Sticks(app, audience);
        await NoReadReceiptsAsync(app, scene);
    }

    /// <summary>With read receipts off, Grace reading the person's message leaves it delivered on the person's side.</summary>
    private static async Task NoReadReceiptsAsync(AppRun app, Scene scene)
    {
        OpenPrivacy(app);
        app.Click("privacy-read");
        app.Click("PrimaryButton");
        app.Gone("privacy-presence");
        Steps.OpenRoom(app);
        app.Type("composer", "Read without a receipt");
        app.Press(FlaUI.Core.WindowsAPI.VirtualKeyShort.ENTER, "composer");
        app.WaitNamed("message", "Read without a receipt", "delivered");
        await scene.Grace.ReadAllAsync(scene.RoomId);
        await Task.Delay(TimeSpan.FromSeconds(5));
        var name = AppRun.NameOf(app.WaitNamed("message", "Read without a receipt"));
        Assert.Contains("delivered", name);
        Assert.DoesNotContain(", read", name);
        app.Shot("03-no-read-receipts");
    }

    private static void OpenPrivacy(AppRun app)
    {
        app.Click("more");
        app.Click("menu-settings");
        app.Click("settings-Privacy");
        app.Find("privacy-presence");
    }

    /// <summary>The person chooses who sees their status and photo, saves, and finds the same choice on reopening.</summary>
    private static void Sticks(AppRun app, string audience)
    {
        OpenPrivacy(app);
        app.Select($"privacy-presence-{audience}");
        app.Select($"privacy-photo-{audience}");
        app.Shot($"01-privacy-{audience}");
        app.Click("PrimaryButton");
        app.Gone("privacy-presence");
        OpenPrivacy(app);
        Assert.True(Retry.WhileFalse(() => Selected(app, $"privacy-presence-{audience}") && Selected(app, $"privacy-photo-{audience}"), TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(250)).Result);
        app.Click("CloseButton");
        app.Gone("privacy-presence");
    }

    private static bool Selected(AppRun app, string id) => app.Find(id).Patterns.SelectionItem.Pattern.IsSelected.Value;

    /// <summary>The person adds Grace from the banner of a direct chat with her.</summary>
    private static void AddGraceAsContact(AppRun app)
    {
        app.Click("room-info");
        app.Click("member", e => AppRun.NameOf(e).Contains("Grace"));
        app.Click("MemberMessage");
        app.Click("stranger-add");
        app.Gone("stranger-add");
    }

    /// <summary>
    /// With the photo for contacts only, the person sets a photo: Grace, a contact sharing a room of contacts, receives
    /// it, and Hedy, let into another room though not a contact, does not.
    /// </summary>
    private static async Task PhotoForContactsAsync(AppRun app, Scene scene)
    {
        OpenPrivacy(app);
        app.Select("privacy-photo-contacts");
        app.Click("PrimaryButton");
        app.Gone("privacy-presence");
        app.Click("more");
        app.Click("menu-settings");
        app.Click("settings-ProfilePhoto");
        app.PickFile(TestFiles.Picture(scene.Data, "ada.bmp", 90));
        app.WaitText("Your profile photo changed");
        Assert.True(await scene.Grace.SeesPhotoAsync(scene.RoomId, "Ada Lovelace"));
        Steps.CreateGroup(app, "Open house");
        app.Click("invite");
        var link = app.Value("invite-text");
        app.Click("CloseButton");
        var hedy = await SecondDevice.CreateAsync("Hedy Lamarr");
        await hedy.AskToJoinAsync(link);
        Steps.LetIn(app);
        var openHouse = await hedy.JoinedAsync();
        await Task.Delay(TimeSpan.FromSeconds(5));
        Assert.Null(await hedy.PhotoOfAsync(openHouse, "Ada Lovelace"));
        app.Shot("02-photo-for-contacts");
    }
}
