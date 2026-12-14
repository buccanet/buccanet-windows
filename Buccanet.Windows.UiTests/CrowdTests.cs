using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// A crowd in the room, on screen: nine guests let in, seven different reactions showing six pills at most, and a
/// count that passes from 9 to 10 widening its pill.
/// </summary>
public sealed class CrowdTests
{
    private const string Hello = "Hello from Windows";
    private static readonly string[] Emojis = ["👍", "❤️", "😂", "😮", "😢", "🙏", "🎉"];

    [Fact]
    public async Task ReactionsOfACrowd()
    {
        using var scene = await Scene.StartAsync("cr-");
        var app = scene.App;
        var guests = await LetInGuestsAsync(app, 9);
        var helloId = await scene.Grace.MessageIdAsync(scene.RoomId, Hello);
        for (var i = 0; i < Emojis.Length; i++) await guests[i].Client.React(scene.RoomId, helloId, Emojis[i]);
        Assert.True(Retry.WhileFalse(() => Pills(app).Count == 6 && Pills(app).Sum(Count) == 6, TimeSpan.FromSeconds(60), TimeSpan.FromMilliseconds(500)).Result);
        app.Shot("01-six-pills");
        foreach (var guest in guests) await guest.Client.React(scene.RoomId, helloId, "👍");
        AutomationElement? Thumbs() => Pills(app).FirstOrDefault(pill => AppRun.NameOf(pill).StartsWith("👍"));
        Assert.True(Retry.WhileFalse(() => Thumbs() is { } pill && Count(pill) == 9, TimeSpan.FromSeconds(60), TimeSpan.FromMilliseconds(500)).Result);
        var nine = Thumbs()!.BoundingRectangle.Width;
        app.Shot("02-nine");
        await scene.Grace.Client.React(scene.RoomId, helloId, "👍");
        Assert.True(Retry.WhileFalse(() => Thumbs() is { } pill && Count(pill) == 10, TimeSpan.FromSeconds(60), TimeSpan.FromMilliseconds(500)).Result);
        Assert.True(Thumbs()!.BoundingRectangle.Width > nine);
        app.Shot("03-ten");
    }

    private static List<AutomationElement> Pills(AppRun app) =>
        app.WaitNamed("message", Hello).FindAllDescendants(cf => cf.ByAutomationId("reaction")).ToList();

    private static int Count(AutomationElement pill) => int.Parse(AppRun.NameOf(pill).Split(", ")[^1]);

    /// <summary>Guests ask to join from the invite link and the person lets each in from room details.</summary>
    private static async Task<List<SecondDevice>> LetInGuestsAsync(AppRun app, int count)
    {
        app.Click("invite");
        var link = app.Value("invite-text");
        app.Click("CloseButton");
        var guests = new List<SecondDevice>();
        for (var i = 1; i <= count; i++)
        {
            var guest = await SecondDevice.CreateAsync($"Guest {i}");
            await guest.AskToJoinAsync(link);
            Steps.LetIn(app);
            await guest.JoinedAsync();
            guests.Add(guest);
        }
        return guests;
    }
}
