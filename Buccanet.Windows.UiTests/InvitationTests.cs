using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Invitations from someone who is not a contact, on screen: Rosa, met in the room, invites the person to her studio;
/// the invitation waits above the list with its count, Accept lands the person in the room, and a second one declined
/// leaves no room behind. An invitation to a chat Rosa deleted before any answer says the chat no longer exists, and a
/// request Grace turns down by leaving her room says so. A request still waiting shows above the list, across a restart,
/// until the room arrives.
/// </summary>
public sealed class InvitationTests
{
    [Fact]
    public async Task InvitedByAStranger()
    {
        using var scene = await Scene.StartAsync("iv-");
        var app = scene.App;
        var rosa = await Steps.LetInAsync(app, "Rosa Parks");
        var ada = await rosa.PersonIdAsync(scene.RoomId, "Ada Lovelace");
        await InviteAsync(rosa, ada, "Rosa's studio");
        Answer(app, "Rosa Parks invites you to Rosa's studio", "invitation-accept");
        app.WaitNamed("room", "Rosa's studio");
        app.Select("room", e => AppRun.NameOf(e).Contains("Rosa's studio"));
        app.WaitNamed("room-title", "Rosa's studio");
        app.Shot("02-accepted");
        await InviteAsync(rosa, ada, "Second studio");
        Answer(app, "Rosa Parks invites you to Second studio", "invitation-decline");
        app.Gone("invitations");
        await Task.Delay(TimeSpan.FromSeconds(3));
        Assert.Null(app.TryFind("room", e => AppRun.NameOf(e).Contains("Second studio")));
        app.Shot("03-declined");
        await DeadInvitationAsync(app, rosa, ada);
        await TurnedDownAsync(app, scene.Grace);
        await WaitingSurvivesRestartAsync(scene);
    }

    /// <summary>
    /// A request still waiting when the app closes shows again once it starts; when Grace lets the person in, the room
    /// arrives and the waiting row goes.
    /// </summary>
    private static async Task WaitingSurvivesRestartAsync(Scene scene)
    {
        var app = scene.App;
        var room = await scene.Grace.Client.CreateRoom("After the restart", Buccanet.Sdk.BuccanetFfiMethods.DefaultRoomPolicy());
        var link = await scene.Grace.Client.CreateInvite(room.RoomId);
        app.Click("join");
        app.Type("join-link", link);
        app.WaitNamed("join-name", "After the restart");
        app.Click("PrimaryButton");
        app.WaitNamed("waiting-join", "After the restart");
        app.Dispose();
        using var again = AppRun.Start(scene.Data, "Light", "en-US");
        again.Prefix = "iv-";
        again.WaitNamed("waiting-join", "After the restart", "Waiting for an admin");
        again.Shot("06-waiting-after-restart");
        await scene.Grace.ApproveAllAsync(room.RoomId);
        again.WaitNamed("room", "After the restart");
        again.Gone("waiting-join");
        again.Shot("07-waiting-ended");
    }

    /// <summary>
    /// The person asks to join Grace's room from its link; Grace, alone there, leaves it, which turns the request down:
    /// the person reads that it was turned down and what to do next.
    /// </summary>
    private static async Task TurnedDownAsync(AppRun app, SecondDevice grace)
    {
        var room = await grace.Client.CreateRoom("Closing soon", Buccanet.Sdk.BuccanetFfiMethods.DefaultRoomPolicy());
        var link = await grace.Client.CreateInvite(room.RoomId);
        app.Click("join");
        app.Type("join-link", link);
        app.WaitNamed("join-name", "Closing soon");
        app.Click("PrimaryButton");
        app.WaitNamed("waiting-join", "Closing soon", "Waiting for an admin");
        app.Shot("05a-waiting");
        for (var attempt = 0; attempt < 40 && (await grace.Client.PendingRequests(room.RoomId)).Length == 0; attempt++) await Task.Delay(500);
        await grace.Client.LeaveRoom(room.RoomId);
        app.Find("notice", e => e.FindAllDescendants().Any(d => AppRun.NameOf(d).Contains("turned down")), TimeSpan.FromSeconds(60));
        app.Gone("waiting-join", e => AppRun.NameOf(e).Contains("Closing soon"));
        Assert.Null(app.TryFind("room", e => AppRun.NameOf(e).Contains("Closing soon")));
        app.Shot("05-turned-down");
    }

    /// <summary>
    /// Rosa opens a direct chat with the person, then deletes it before any answer: accepting the invitation then says
    /// the chat no longer exists, and the invitation and its count go.
    /// </summary>
    private static async Task DeadInvitationAsync(AppRun app, SecondDevice rosa, string ada)
    {
        var direct = await rosa.Client.OpenDirect(ada);
        app.WaitNamed("invitations", "1 invitation");
        await rosa.Client.LeaveRoom(direct.RoomId);
        app.Click("invitations");
        app.WaitNamed("invitation", "Rosa Parks wants to chat with you");
        app.Click("invitation-accept");
        app.Gone("invitation");
        app.Click("CloseButton");
        app.Find("notice", e => e.FindAllDescendants().Any(d => AppRun.NameOf(d).Contains("This chat no longer exists")));
        app.Gone("invitations");
        app.Shot("04-dead-invitation");
    }

    private static async Task InviteAsync(SecondDevice rosa, string ada, string title)
    {
        var room = await rosa.Client.CreateRoom(title, Buccanet.Sdk.BuccanetFfiMethods.DefaultRoomPolicy());
        await rosa.Client.InviteContacts(room.RoomId, [ada]);
    }

    /// <summary>The invitation shows above the list with its count; its line names who invites and where; then the answer.</summary>
    private static void Answer(AppRun app, string line, string button)
    {
        app.WaitNamed("invitations", "1 invitation");
        app.Click("invitations");
        app.WaitNamed("invitation", line);
        app.Shot(button == "invitation-accept" ? "01-invitation" : "02b-second-invitation");
        app.Click(button);
        app.Gone("invitation");
        app.Click("CloseButton");
    }
}
