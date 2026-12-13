using Buccanet.Sdk;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Walks the main flows of waves 1 to 6 in the built app, as a person would, with a second member answering from
/// the session code. Each step leaves a screenshot; the assertions read the UI tree.
/// </summary>
public sealed partial class WalkThroughTests
{
    private const string Room = "Launch plan";
    private readonly string _data = Path.Combine(Path.GetTempPath(), "buccanet-ui-" + Guid.NewGuid());

    [Fact]
    public async Task EveryWaveOnScreen()
    {
        string roomId;
        SecondDevice grace;
        using (var app = AppRun.Start(_data, "Light", "en-US"))
        {
            Onboard(app);
            CreateGroup(app);
            SendFirstMessage(app);
            (grace, roomId) = await BringInGraceAsync(app);
            await ConversationAsync(app, grace, roomId);
            MessageInfo(app);
            await FromGraceAsync(app, grace, roomId);
            ReactAndReply(app);
            AskPoll(app);
            Search(app);
            DetailsAndSettings(app);
            Attachments(app);
            Voice(app);
            Lock(app);
            Stranger(app);
            await NotificationAsync(app, grace, roomId);
            Narrow(app);
        }
        using (var dark = AppRun.Start(_data, "Dark", "en-US"))
        {
            OpenRoom(dark);
            dark.Shot("40-dark");
        }
        using var french = AppRun.Start(_data, "Light", "fr-FR");
        Assert.Equal("Salons", AppRun.NameOf(french.Find("nav-rooms")));
        OpenRoom(french);
        french.Shot("41-french");
    }

    private static void Onboard(AppRun app)
    {
        app.Shot("01-onboarding");
        app.Type("name", "Ada Lovelace");
        app.Click("start");
        app.Find("new-room");
        app.Shot("02-rooms-empty");
    }

    /// <summary>The new group in its three steps: people, then name and photo, then settings.</summary>
    private static void CreateGroup(AppRun app)
    {
        app.Click("new-room");
        app.Find("people");
        app.Shot("03-group-people");
        app.Click("PrimaryButton");
        app.Type("group-title", Room);
        app.Shot("04-group-about");
        app.Click("PrimaryButton");
        app.Shot("05-group-settings");
        app.Click("PrimaryButton");
        Assert.Equal(Room, AppRun.NameOf(app.Find("room-title")));
        app.WaitNamed("room", Room);
        app.Shot("06-room-open");
    }

    /// <summary>The text shows at once and climbs to sent; the composer is empty again.</summary>
    private static void SendFirstMessage(AppRun app)
    {
        app.Type("composer", "Hello from Windows");
        app.Press(VirtualKeyShort.ENTER, "composer");
        app.WaitNamed("message", "Hello from Windows", "sent");
        Assert.Equal("", app.Value("composer"));
        app.Shot("07-sent");
    }

    /// <summary>Grace asks to join from the invite link and the person lets her in from the room details.</summary>
    private static async Task<(SecondDevice, string)> BringInGraceAsync(AppRun app)
    {
        app.Click("invite");
        var link = app.Value("invite-text");
        app.Shot("08-invite");
        app.Click("CloseButton");
        var grace = await SecondDevice.CreateAsync("Grace Hopper");
        await grace.AskToJoinAsync(link);
        LetIn(app);
        var roomId = await grace.JoinedAsync();
        return (grace, roomId);
    }

    private static void LetIn(AppRun app)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            app.Click("room-info");
            if (app.TryFind("RequestLetIn") is not null)
            {
                app.Shot("09-join-request");
                app.Click("RequestLetIn");
                app.Click("CloseButton");
                return;
            }
            app.Click("CloseButton");
            Thread.Sleep(1000);
        }
        throw new TimeoutException("Grace's join request never showed.");
    }

    /// <summary>Grace types, answers and reads: the status line, her bubble and the read ticks follow.</summary>
    private static async Task ConversationAsync(AppRun app, SecondDevice grace, string roomId)
    {
        await grace.Client.SetTyping(roomId, true);
        app.WaitNamed("room-status", "Grace", "typing");
        app.Shot("10-typing");
        await grace.Client.QueueText(roomId, "Hello Ada, Grace here https://buccanet.com");
        app.WaitNamed("message", "Grace Hopper", "Hello Ada");
        await grace.ReadAllAsync(roomId);
        app.WaitNamed("message", "Hello from Windows", "read");
        app.Shot("11-read");
    }

    /// <summary>A reaction from the context menu shows as a pill, and a reply carries its quote.</summary>
    private static void ReactAndReply(AppRun app)
    {
        app.ContextMenu(app.WaitNamed("message", "Hello Ada"));
        app.Find("react-1");
        app.Shot("12-context-menu");
        app.Click("react-1");
        app.WaitNamed("reaction", "👍", "1");
        app.Shot("13-reaction");
        app.ContextMenu(app.WaitNamed("message", "Hello Ada"));
        app.Click("action-reply");
        app.Find("composer-banner");
        app.Type("composer", "Replying with a quote");
        app.Press(VirtualKeyShort.ENTER, "composer");
        var reply = app.WaitNamed("message", "Replying with a quote");
        Assert.NotNull(reply.FindFirstDescendant(cf => cf.ByAutomationId("quote")));
        app.Shot("14-reply");
    }

    /// <summary>A poll with a deadline, asked from the attachment menu.</summary>
    private static void AskPoll(AppRun app)
    {
        app.Click("attach");
        app.Click("AttachPoll");
        app.Type("poll-question", "Lunch?");
        app.Type("poll-option-1", "Pizza");
        app.Type("poll-option-2", "Sushi");
        app.Click("poll-deadline");
        app.Shot("15-poll-composer");
        app.Click("PrimaryButton");
        app.WaitNamed("poll-option", "Pizza");
        app.Find("poll-status", e => AppRun.NameOf(e).Contains("closes"));
        app.Shot("16-poll");
    }

    /// <summary>Search finds the messages with their words, then a chip keeps the query to one kind.</summary>
    private static void Search(AppRun app)
    {
        app.Type("search", "Hello");
        app.Find("search-result");
        app.Shot("17-search");
        app.Click("kind-Links");
        app.WaitNamed("search-result", "Grace");
        Assert.Null(app.TryFind("search-result", e => AppRun.NameOf(e).Contains("from Windows")));
        app.Shot("18-search-links");
        app.Press(VirtualKeyShort.ESCAPE);
    }

    private static void DetailsAndSettings(AppRun app)
    {
        app.Click("room-info");
        app.Find("member");
        app.Shot("19-room-details");
        app.Click("CloseButton");
        app.Click("more");
        app.Click("menu-settings");
        app.Find("settings-link-previews");
        app.Shot("20-settings");
        app.Click("CloseButton");
    }

    /// <summary>A direct chat with Grace, met in the room but not a contact, opens with the calm banner.</summary>
    private static void Stranger(AppRun app)
    {
        app.Click("room-info");
        app.Click("member", e => AppRun.NameOf(e).Contains("Grace"));
        app.Click("MemberMessage");
        app.Find("stranger");
        app.Find("stranger-add");
        app.WaitNamed("room-title", "Grace Hopper");
        app.Shot("21-stranger");
    }

    /// <summary>A narrow window shows one pane with a way back to the list.</summary>
    private static void Narrow(AppRun app)
    {
        app.Resize(640, 800);
        app.Find("back");
        app.Shot("22-narrow-room");
        app.Click("back");
        app.Find("new-room");
        app.Shot("23-narrow-list");
        app.Maximize();
    }

    private static void OpenRoom(AppRun app)
    {
        app.Select("room", e => AppRun.NameOf(e).Contains(Room));
        app.WaitNamed("message", "Hello from Windows");
    }
}
