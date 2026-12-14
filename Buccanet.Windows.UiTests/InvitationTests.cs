using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Invitations from someone who is not a contact, on screen: Rosa, met in the room, invites the person to her studio;
/// the invitation waits above the list with its count, Accept lands the person in the room, and a second one declined
/// leaves no room behind. An invitation to a chat Rosa deleted before any answer says the chat no longer exists.
/// </summary>
public sealed class InvitationTests
{
    [Fact]
    public async Task InvitedByAStranger()
    {
        using var scene = await Scene.StartAsync("iv-");
        var app = scene.App;
        var rosa = await LetInRosaAsync(app);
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

    /// <summary>Rosa asks to join from the invite link and the person lets her in, so each holds the other's card.</summary>
    private static async Task<SecondDevice> LetInRosaAsync(AppRun app)
    {
        app.Click("invite");
        var link = app.Value("invite-text");
        app.Click("CloseButton");
        var rosa = await SecondDevice.CreateAsync("Rosa Parks");
        await rosa.AskToJoinAsync(link);
        Steps.LetIn(app);
        await rosa.JoinedAsync();
        return rosa;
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
