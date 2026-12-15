using Buccanet.Sdk;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Walks the main flows of waves 1 to 6 in the built app, as a person would, with a second member answering from
/// the session code. Each step leaves a screenshot; the assertions read the UI tree.
/// </summary>
public sealed partial class WalkThroughTests
{
    private readonly string _data = Path.Combine(Path.GetTempPath(), "buccanet-ui-" + Guid.NewGuid());

    [Fact]
    public async Task EveryWaveOnScreen()
    {
        string roomId;
        SecondDevice grace;
        using (var app = AppRun.Start(_data, "Light", "en-US"))
        {
            Steps.Onboard(app);
            Steps.CreateGroup(app);
            Steps.SendFirstMessage(app);
            (grace, roomId) = await Steps.BringInGraceAsync(app);
            await ConversationAsync(app, grace, roomId);
            MessageInfo(app);
            await FromGraceAsync(app, grace, roomId);
            ReactAndReply(app);
            AskPoll(app);
            await PollVotesAsync(app, grace, roomId);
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
            Steps.OpenRoom(dark);
            dark.Shot("40-dark");
        }
        using var french = AppRun.Start(_data, "Light", "fr-FR");
        Assert.Equal("Salons", AppRun.NameOf(french.Find("nav-rooms")));
        Steps.OpenRoom(french);
        french.Shot("41-french");
        // Every word the app shows comes from the French catalogue: no key in place of its text, no English left. The
        // title bar's system menu and buttons are Windows' own, in the runner's language.
        var chrome = french.Window.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.TitleBar))
            .SelectMany(bar => bar.FindAllDescendants().Prepend(bar)).Select(e => string.Join(".", e.Properties.RuntimeId.Value)).ToHashSet();
        var names = french.Window.FindAllDescendants()
            .Where(e => !chrome.Contains(string.Join(".", e.Properties.RuntimeId.Value)))
            .Select(AppRun.NameOf).Where(name => name.Length > 0);
        Assert.Empty(Catalogue.Strays(names, french: true));
    }

    /// <summary>
    /// Grace types until the status shows, signalling again as a typing app does: typing is a courtesy signal, and
    /// one of them can be lost on the way.
    /// </summary>
    private static async Task TypingAsync(AppRun app, SecondDevice grace, string roomId)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            await grace.Client.SetTyping(roomId, false);
            await grace.Client.SetTyping(roomId, true);
            if (app.TryWait("room-status", e => AppRun.NameOf(e).Contains("typing"), TimeSpan.FromSeconds(3)) is not null) break;
        }
        app.WaitNamed("room-status", "Grace", "typing");
    }

    private static async Task ConversationAsync(AppRun app, SecondDevice grace, string roomId)
    {
        await TypingAsync(app, grace, roomId);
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

    /// <summary>
    /// Grace votes for Sushi: the option's count follows on the card, and the voters sheet lists her under it.
    /// </summary>
    private static async Task PollVotesAsync(AppRun app, SecondDevice grace, string roomId)
    {
        var poll = await grace.PollIdAsync(roomId, "Lunch?");
        await grace.Client.Vote(roomId, poll, [1]);
        app.WaitNamed("poll-option", "Sushi, 1 vote");
        Assert.Equal(1, Share(app, "Sushi"), 2);
        Assert.Equal(0, Share(app, "Pizza"), 2);
        app.Click("poll-option", e => AppRun.NameOf(e).StartsWith("Pizza", StringComparison.Ordinal));
        app.WaitNamed("poll-option", "Pizza, 1 vote, your choice");
        Assert.True(Retry.WhileFalse(() => Math.Abs(Share(app, "Pizza") - 0.5) < 0.01 && Math.Abs(Share(app, "Sushi") - 0.5) < 0.01,
            TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(200)).Result, "The bars did not follow the vote.");
        app.Shot("16a-poll-bars");
        app.Click("poll-voters");
        app.WaitText("Grace Hopper");
        app.WaitText("Sushi · 1");
        app.Shot("16b-poll-voters");
        app.Click("CloseButton");
    }

    /// <summary>The share of the votes an option's bar shows.</summary>
    private static double Share(AppRun app, string option) =>
        app.Find("poll-option", e => AppRun.NameOf(e).StartsWith(option, StringComparison.Ordinal))
            .FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.ProgressBar))?.Patterns.RangeValue.Pattern.Value.Value
        ?? throw new InvalidOperationException($"The option {option} shows no bar.");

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
        Steps.OpenChatWithGrace(app);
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

}
