using FlaUI.Core.AutomationElements;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>Rows that change in place, and the states a bubble reads out.</summary>
public sealed partial class PolishTests
{
    /// <summary>
    /// A message that arrives leaves the rows on screen as they are, the same elements; a message Grace edits changes
    /// in its own row, once, with the new words.
    /// </summary>
    private static async Task RowsKeepTheirElementAsync(AppRun app, Scene scene)
    {
        await scene.Grace.Client.QueueText(scene.RoomId, "Plan, first wording");
        var row = app.WaitNamed("message", "Plan, first wording");
        var kept = app.WaitNamed("message", "Line 14 of the plan");
        var (rowId, keptId) = (Runtime(row), Runtime(kept));
        await scene.Grace.Client.QueueText(scene.RoomId, "A message below");
        app.WaitNamed("message", "A message below");
        Assert.Equal(keptId, Runtime(app.WaitNamed("message", "Line 14 of the plan")));
        var id = await scene.Grace.MessageIdAsync(scene.RoomId, "Plan, first wording");
        await scene.Grace.Client.EditMessage(scene.RoomId, id, "Plan, second wording");
        var edited = app.WaitNamed("message", "Plan, second wording", "edited");
        Assert.Equal(rowId, Runtime(edited));
        Assert.Null(app.TryFind("message", e => AppRun.NameOf(e).Contains("first wording")));
        Assert.Single(app.Window.FindAllDescendants(cf => cf.ByAutomationId("message")), e => AppRun.NameOf(e).Contains("Plan, second"));
        app.Shot("10-edited-in-place");
    }

    private static string Runtime(AutomationElement element) => string.Join(".", element.Properties.RuntimeId.Value);

    /// <summary>
    /// A bubble says its states as they change: read by Grace, a reaction, starred and pinned by the person, edited,
    /// and deleted for everyone.
    /// </summary>
    private static async Task BubbleStatesAsync(AppRun app, Scene scene)
    {
        await scene.Grace.ReadAllAsync(scene.RoomId);
        app.WaitNamed("message", Hello, "read", "🎉 1");
        app.ContextMenu(app.WaitNamed("message", Hello));
        app.Click("action-star");
        app.WaitNamed("message", Hello, "starred");
        app.ContextMenu(app.WaitNamed("message", Hello));
        app.Click("action-pin");
        app.Click("PrimaryButton");
        app.WaitNamed("message", Hello, "starred", "pinned");
        app.Shot("11-states");
        var id = await scene.Grace.MessageIdAsync(scene.RoomId, "A message below");
        await scene.Grace.Client.DeleteForEveryone(scene.RoomId, id);
        app.WaitNamed("message", "Grace Hopper", "This message was deleted");
        app.Shot("12-deleted");
    }

    /// <summary>
    /// The direct chat with Grace shows her initials; once she sets a photo, the header shows it, decoded at the size
    /// it is drawn.
    /// </summary>
    private static async Task PhotoAsync(AppRun app, Scene scene)
    {
        Steps.OpenChatWithGrace(app);
        await scene.Grace.DirectWithAsync("Ada Lovelace");
        var initials = app.Pixels("room-info");
        app.Shot("13-initials");
        var from = app.TraceLines().Length;
        var photoId = await scene.Grace.Client.SetPhoto(await TestFiles.PhotoAsync(scene.Data));
        Lines(app, from, $"picture: {photoId} decoded at 96 px");
        Assert.True(Changes(app, app.Find("room-info"), [initials]), "The header kept Grace's initials.");
        app.Shot("14-photo");
        // The list's row and the header asked for the photo together: it was decoded once, for both.
        Assert.Single(TraceSince(app, from), line => line.Contains($"picture: {photoId} decoded"));
    }
}
