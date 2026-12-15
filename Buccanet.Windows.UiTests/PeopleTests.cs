using FlaUI.Core.AutomationElements;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// People in a group, the WhatsApp way: Grace's photo beside her messages and her name above them open her info, with
/// her safety number, Message, Add contact then Remove contact, Report and Block; the members list opens the same, and
/// the person's own row opens their profile. In a group the person did not make, the settings stand read only; in
/// their own, turning Approve new members off lets in who waits.
/// </summary>
public sealed class PeopleTests
{
    private const string Grace = "Grace Hopper";

    [Fact]
    public async Task PeopleInAGroup()
    {
        using var scene = await Scene.StartAsync("pp-");
        var app = scene.App;
        app.Maximize();
        await scene.Grace.Client.QueueText(scene.RoomId, "Grace writes in the group");
        var bubble = app.WaitNamed("message", "Grace writes in the group");
        AvatarOpensInfo(app, bubble);
        NameOpensInfo(app);
        MembersListAndOwnProfile(app);
        await ReadOnlySettingsAsync(app, scene.Grace);
        await ApprovalOffAsync(app);
    }

    /// <summary>
    /// Rosa asks to join the person's group and waits; the person turns Approve new members off, the group's line says
    /// so, and Rosa comes in without anyone letting her in.
    /// </summary>
    private static async Task ApprovalOffAsync(AppRun app)
    {
        app.Select("room", e => AppRun.NameOf(e).Contains(Steps.Room));
        app.WaitNamed("room-title", Steps.Room);
        app.Click("invite");
        var link = app.Value("invite-text");
        app.Click("CloseButton");
        var rosa = await SecondDevice.CreateAsync("Rosa Parks");
        await rosa.AskToJoinAsync(link);
        app.Click("room-info");
        app.Find("approval-note");
        app.Click("approve-members");
        app.Shot("05-approval-off");
        app.Click("CloseButton");
        app.WaitNamed("timeline-note", "join without approval");
        await rosa.JoinedAsync();
        app.WaitNamed("timeline-note", "Rosa Parks");
        app.Shot("06-let-in-by-the-setting");
    }

    /// <summary>The avatar is a button the keyboard reaches; pressed, it opens Grace's info, where she becomes a contact and stops being one.</summary>
    private static void AvatarOpensInfo(AppRun app, AutomationElement bubble)
    {
        var avatar = bubble.FindFirstDescendant(cf => cf.ByAutomationId("author-avatar")) ?? throw new InvalidOperationException("Grace's message shows no avatar.");
        Assert.True(avatar.Properties.IsKeyboardFocusable.Value, "The avatar cannot be reached with the keyboard.");
        Assert.Contains(Grace, AppRun.NameOf(avatar));
        app.Shot("01-avatar");
        app.Activate(avatar);
        InfoOfGrace(app);
        app.Click("member-contact");
        app.WaitNamed("member-contact", "Remove contact");
        app.Shot("02-person-info");
        app.Click("member-contact");
        app.WaitNamed("member-contact", "Add contact");
        app.Click("CloseButton");
        app.Gone("safety-number");
    }

    /// <summary>Grace's info: her safety number, Message, Add contact, Report and Block.</summary>
    private static void InfoOfGrace(AppRun app)
    {
        app.Find("safety-number");
        foreach (var id in new[] { "MemberMessage", "member-contact", "MemberReport", "MemberBlock" }) app.Find(id);
        app.WaitNamed("member-contact", "Add contact");
    }

    /// <summary>Her name above the bubble opens the same info.</summary>
    private static void NameOpensInfo(AppRun app)
    {
        app.MouseClick("author");
        InfoOfGrace(app);
        app.Click("CloseButton");
        app.Gone("safety-number");
    }

    /// <summary>The members list opens Grace's info too, and the person's own row opens their profile.</summary>
    private static void MembersListAndOwnProfile(AppRun app)
    {
        app.Click("room-info");
        app.Click("member", e => AppRun.NameOf(e).Contains(Grace));
        InfoOfGrace(app);
        app.Click("CloseButton");
        app.Click("room-info");
        app.Click("member", e => AppRun.NameOf(e).Contains("Ada Lovelace"));
        app.Find("MemberEditProfile");
        app.Shot("03-own-profile");
        app.Click("CloseButton");
    }

    /// <summary>In Grace's group, the person sees its settings as they stand, read only, with the note that only admins change them.</summary>
    private static async Task ReadOnlySettingsAsync(AppRun app, SecondDevice grace)
    {
        var room = await grace.Client.CreateRoom("Grace's crew", Buccanet.Sdk.BuccanetFfiMethods.DefaultRoomPolicy());
        var link = await grace.Client.CreateInvite(room.RoomId);
        app.Click("join");
        app.Type("join-link", link);
        app.WaitNamed("join-name", "Grace's crew");
        app.Click("PrimaryButton");
        await grace.ApproveAllAsync(room.RoomId);
        app.Select("room", e => AppRun.NameOf(e).Contains("Grace's crew"));
        app.WaitNamed("room-title", "Grace's crew");
        app.Click("room-info");
        app.Find("only-admins-change");
        Assert.False(app.Find("who-writes").IsEnabled, "A member who is not an admin can change who sends messages.");
        Assert.False(app.Find("share-history").IsEnabled, "A member who is not an admin can change the history setting.");
        app.WaitNamed("member", Grace, "group admin");
        // Opening the settings changes none of them: no edit goes out, so none is refused.
        Thread.Sleep(1000);
        Assert.Null(app.TryFind("notice", e => e.FindAllDescendants().Any(d => AppRun.NameOf(d).Contains("didn’t work"))));
        app.Shot("04-read-only-settings");
        app.Click("CloseButton");
    }
}
