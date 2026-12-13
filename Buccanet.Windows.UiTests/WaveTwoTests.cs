using FlaUI.Core.AutomationElements;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>Wave 2 on screen: edit, delete for me with undo, delete for everyone, stars and pins, styles and mentions,
/// multi selection and forwarding with attachments.</summary>
public sealed class WaveTwoTests
{
    [Fact]
    public async Task ActingOnMessages()
    {
        using var scene = await Scene.StartAsync("w2-");
        var app = scene.App;
        Edit(app);
        DeleteAndUndo(app);
        StarAndPin(app);
        StylesAndMention(app);
        Selection(app);
        Forward(app, scene.Data);
    }

    private static AutomationElement Message(AppRun app, params string[] words) => app.WaitNamed("message", words);

    private static void Edit(AppRun app)
    {
        Steps.Send(app, "Draft wording");
        app.ContextMenu(Message(app, "Draft wording"));
        app.Click("action-edit");
        app.WaitNamed("composer-banner", "Editing");
        app.Shot("01-editing");
        app.Type("composer", "Final wording");
        app.Press(VirtualKeyShort.ENTER, "composer");
        var edited = app.Find("message", e => AppRun.NameOf(e).Contains("Final wording") && e.FindFirstDescendant(cf => cf.ByAutomationId("edited")) is not null);
        Assert.NotNull(edited);
        app.Shot("02-edited");
    }

    private static void DeleteAndUndo(AppRun app)
    {
        Steps.Send(app, "Delete me for a moment");
        app.ContextMenu(Message(app, "Delete me for a moment"));
        app.Click("action-delete");
        app.Click("PrimaryButton");
        app.Gone("message", e => AppRun.NameOf(e).Contains("Delete me for a moment"));
        app.Find("undo");
        app.Shot("03-deleted-for-me");
        app.Click("undo-button");
        Message(app, "Delete me for a moment");
        app.ContextMenu(Message(app, "Delete me for a moment"));
        app.Click("action-delete");
        app.Click("SecondaryButton");
        Message(app, "This message was deleted");
        app.Shot("04-deleted-for-everyone");
    }

    private static void StarAndPin(AppRun app)
    {
        app.ContextMenu(Message(app, "Final wording"));
        app.Click("action-star");
        app.Find("message", e => AppRun.NameOf(e).Contains("Final wording") && e.FindFirstDescendant(cf => cf.ByAutomationId("starred")) is not null);
        app.ContextMenu(Message(app, "Final wording"));
        app.Click("action-pin");
        app.Click("PrimaryButton");
        app.WaitNamed("pinned-text", "Final wording");
        app.Shot("05-starred-pinned");
    }

    /// <summary>Styles render without their markers, and @ opens the members to pick from.</summary>
    private static void StylesAndMention(AppRun app)
    {
        app.Type("composer", "*bold* and _italic_ for ");
        app.Keys("composer", "@Gr");
        app.WaitNamed("mentions");
        app.Shot("06-mention-picker");
        app.Press(VirtualKeyShort.ENTER);
        app.Press(VirtualKeyShort.ENTER, "composer");
        var styled = Message(app, "bold and italic for", "@Grace Hopper");
        Assert.DoesNotContain("*bold*", AppRun.NameOf(styled));
        app.Shot("07-styles-mention");
    }

    private static void Selection(AppRun app)
    {
        app.ContextMenu(Message(app, "Final wording"));
        app.Click("action-select");
        app.WaitNamed("selection-count", "1");
        var other = Message(app, "Hello from Windows").FindFirstDescendant(cf => cf.ByAutomationId("select-box"))
            ?? throw new InvalidOperationException("The message shows no selection box.");
        other.Patterns.Toggle.Pattern.Toggle();
        app.WaitNamed("selection-count", "2");
        app.Shot("08-selection");
        app.Click("selection-copy");
        app.Gone("selection-count");
    }

    /// <summary>A picture forwarded into a second room arrives there marked forwarded, with its picture.</summary>
    private static void Forward(AppRun app, string folder)
    {
        Steps.CreateGroup(app, "Second room");
        Steps.OpenRoom(app);
        app.Click("attach");
        app.Click("AttachGallery");
        app.PickFile(TestFiles.Picture(folder));
        app.Click("PrimaryButton");
        var photo = app.Find("message", e => e.FindFirstDescendant(cf => cf.ByAutomationId("media-tile")) is not null);
        app.ContextMenu(photo);
        app.Click("action-forward");
        app.Choose("forward-rooms", "Second room");
        app.Shot("09-forward-sheet");
        app.Click("PrimaryButton");
        app.Select("room", e => AppRun.NameOf(e).Contains("Second room"));
        app.Find("message", e => e.FindFirstDescendant(cf => cf.ByAutomationId("forwarded")) is not null && e.FindFirstDescendant(cf => cf.ByAutomationId("media-tile")) is not null);
        app.Shot("10-forwarded");
    }
}
