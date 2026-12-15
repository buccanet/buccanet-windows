using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>Wave 5 on screen: the join preview, admins only seen by a member, disappearing messages, an event answered,
/// @all, a revoked link, the safety number verified, report and block, and leaving the room.</summary>
public sealed class WaveFiveTests
{
    [Fact]
    public async Task Rooms()
    {
        using var scene = await Scene.StartAsync("w5-");
        var app = scene.App;
        var announcements = await AdminsOnlyAsync(app, scene.Grace);
        await PrivateReplyAsync(app, scene.Grace, announcements);
        await ShortDisappearingAsync(app, scene.Grace, announcements);
        Steps.OpenRoom(app);
        Disappearing(app);
        EveryoneMention(app);
        await EventAsync(app, scene.Grace, scene.RoomId);
        await ReminderAsync(app, scene.Grace, scene.RoomId);
        OwnRoomLink(app);
        RevokedLink(app);
        Safety(app);
        ReportAndBlock(app);
        await LeaveHandingOverAsync(app, scene.Grace, scene.RoomId);
    }

    /// <summary>
    /// The admin makes a link and revokes every link of the room from room details; pasting it to join then says it
    /// expired or was revoked.
    /// </summary>
    private static void RevokedLink(AppRun app)
    {
        app.Click("invite");
        var link = app.Value("invite-text");
        app.Click("CloseButton");
        app.Click("room-info");
        app.Find("InviteRevoke");
        app.Shot("04c-invite-links");
        while (app.Count("InviteRevoke") is var left and > 0)
        {
            app.Click("InviteRevoke");
            Assert.True(Retry.WhileTrue(() => app.Count("InviteRevoke") >= left, TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(250)).Result);
        }
        app.WaitText("No invite link made on this device");
        app.Click("CloseButton");
        app.Click("join");
        app.Type("join-link", link);
        app.WaitText("expired or an admin revoked it");
        app.Shot("04d-revoked-link");
        app.Click("CloseButton");
    }

    /// <summary>The person opens a link to a room they are in: the dialog says so and Open takes them there.</summary>
    private static void OwnRoomLink(AppRun app)
    {
        app.Click("invite");
        var link = app.Value("invite-text");
        app.Click("CloseButton");
        app.Select("room", e => AppRun.NameOf(e).Contains("Announcements"));
        app.Click("join");
        app.Type("join-link", link);
        app.WaitNamed("join-already", "already in this room");
        app.WaitNamed("join-name", Steps.Room);
        app.Shot("04e-already-in");
        app.Click("PrimaryButton");
        app.WaitNamed("room-title", Steps.Room);
    }

    /// <summary>
    /// The person pastes Grace's link to her announcements room and recognizes it before asking: its name, one member and
    /// an admin who decides. Once in, the room opens with the line You joined, and where only admins write, the
    /// composer gives way to the sentence.
    /// </summary>
    private static async Task<string> AdminsOnlyAsync(AppRun app, SecondDevice grace)
    {
        var room = await grace.Client.CreateRoom("Announcements", Buccanet.Sdk.BuccanetFfiMethods.DefaultRoomPolicy());
        await grace.Client.SetRoomSettings(room.RoomId, new Buccanet.Sdk.SettingsEdit(true, null, null, null, null, null));
        var link = await grace.Client.CreateInvite(room.RoomId);
        app.Click("join");
        app.Type("join-link", link);
        app.WaitNamed("join-name", "Announcements");
        app.WaitNamed("join-members", "1 member");
        app.Find("join-door");
        app.Shot("00-join-preview");
        app.Click("PrimaryButton");
        await grace.ApproveAllAsync(room.RoomId);
        app.Select("room", e => AppRun.NameOf(e).Contains("Announcements"));
        app.Find("admins-only");
        app.WaitNamed("timeline-note", "You joined");
        app.Shot("01-admins-only");
        return room.RoomId;
    }

    /// <summary>
    /// Where only admins write, the note points to private replies. The person answers Grace's post in their direct
    /// chat: the reply bar and the sent quote name the room, Grace receives it with its origin, and the quote leads
    /// back to the post.
    /// </summary>
    private static async Task PrivateReplyAsync(AppRun app, SecondDevice grace, string roomId)
    {
        await grace.Client.QueueText(roomId, "The launch is on Friday");
        var post = app.WaitNamed("message", "The launch is on Friday");
        app.WaitNamed("admins-only", "reply privately");
        app.ContextMenu(post);
        app.Click("action-replyprivately");
        app.WaitNamed("room-title", "Grace Hopper");
        app.WaitNamed("composer-banner", "Replying to Grace Hopper · Announcements");
        app.Shot("01a-private-reply");
        app.Type("composer", "Count me in");
        app.Press(VirtualKeyShort.ENTER, "composer");
        var sent = app.WaitNamed("message", "Count me in");
        Assert.Contains("Announcements", string.Join(" ", sent.FindAllDescendants().Select(AppRun.NameOf)));
        var received = await grace.ReceivedAsync("Count me in");
        Assert.Equal(roomId, received.ReplyTo?.Origin?.RoomId);
        app.Shot("01b-private-reply-sent");
        app.Click("quote");
        app.WaitNamed("room-title", "Announcements");
        app.WaitNamed("message", "The launch is on Friday");
    }

    /// <summary>
    /// With messages set to disappear after 30 seconds, Grace's message shows it, then leaves the room by itself, and
    /// the room list stops quoting it.
    /// </summary>
    private static async Task ShortDisappearingAsync(AppRun app, SecondDevice grace, string roomId)
    {
        await grace.Client.SetRoomSettings(roomId, new Buccanet.Sdk.SettingsEdit(null, 30, null, null, null, null));
        await grace.Client.QueueText(roomId, "Gone in thirty seconds");
        app.WaitNamed("message", "Gone in thirty seconds", "disappears");
        app.Find("room-preview", e => AppRun.NameOf(e).Contains("Gone in thirty seconds"));
        app.Shot("01b-disappears-soon");
        app.Gone("message", e => AppRun.NameOf(e).Contains("Gone in thirty seconds"), TimeSpan.FromSeconds(90));
        app.Gone("room-preview", e => AppRun.NameOf(e).Contains("Gone in thirty seconds"));
        app.Shot("01c-disappeared");
    }

    private static void Disappearing(AppRun app)
    {
        app.Click("room-info");
        app.Choose("disappearing-choice", "24 hours");
        app.Click("CloseButton");
        app.WaitNamed("timeline-note", "disappear", "24 hours");
        Steps.Send(app, "This one goes in a day");
        app.WaitNamed("message", "goes in a day", "disappears");
        app.Shot("02-disappearing");
    }

    private static void EveryoneMention(AppRun app)
    {
        app.Type("composer", "Heads up ");
        app.Keys("composer", "@al");
        app.WaitNamed("mentions");
        app.Shot("03-mention-everyone");
        app.Press(VirtualKeyShort.ENTER);
        app.Press(VirtualKeyShort.ENTER, "composer");
        app.WaitNamed("message", "Heads up", "@all");
    }

    /// <summary>An event proposed here, answered Going by Grace and Maybe by the person.</summary>
    private static async Task EventAsync(AppRun app, SecondDevice grace, string roomId)
    {
        app.Click("attach");
        app.Click("AttachEvent");
        app.Type("event-title", "Launch party");
        app.Click("PrimaryButton");
        app.WaitNamed("event-name", "Launch party");
        await grace.AnswerEventAsync(roomId, Buccanet.Sdk.RsvpAnswer.Going);
        app.WaitNamed("EventGoing", "1");
        app.Click("EventMaybe");
        app.WaitNamed("EventMaybe", "1");
        app.Shot("04-event");
    }

    /// <summary>
    /// An event Grace proposes sixteen minutes ahead, which the person answers Going: its reminder is due a minute later,
    /// fifteen minutes before the start, as a notification when the runner shows them.
    /// </summary>
    private static async Task ReminderAsync(AppRun app, SecondDevice grace, string roomId)
    {
        var start = DateTimeOffset.Now.AddMinutes(16).ToString("yyyy-MM-ddTHH:mm:sszzz");
        await grace.Client.QueueEvent(roomId, new Buccanet.Sdk.EventInfo("Launch sync", start, null, null, null, false));
        app.WaitNamed("event-name", "Launch sync");
        var card = app.WaitNamed("message", "Launch sync");
        app.Activate(card.FindFirstDescendant(cf => cf.ByAutomationId("EventGoing")) ?? throw new InvalidOperationException("The event shows no Going."));
        var reminder = app.OnDesktop("Launch sync starts soon", TimeSpan.FromSeconds(100));
        if (reminder is not null)
        {
            app.Shot("04b-reminder");
            AppRun.Note("reminder: the notification showed a minute after answering Going");
            return;
        }
        var history = ToastHistory.Texts();
        AppRun.Note(history.Any(text => text.Contains("Launch sync"))
            ? "reminder: the notification history holds the reminder"
            : "reminder: no reminder showed and the notification history held none");
    }

    private static void Safety(AppRun app)
    {
        app.Click("room-info");
        app.Click("member", e => AppRun.NameOf(e).Contains("Grace"));
        app.Find("safety-number");
        app.Shot("05-safety-number");
        app.Click("safety-verified");
        app.Click("CloseButton");
        app.Click("room-info");
        app.WaitNamed("member", "Grace", "verified");
        app.Shot("06-verified");
        app.Click("CloseButton");
    }

    private static void ReportAndBlock(AppRun app)
    {
        app.Click("room-info");
        app.Click("member", e => AppRun.NameOf(e).Contains("Grace"));
        app.Click("MemberReport");
        app.Click("report-block");
        app.Shot("07-report");
        app.Click("PrimaryButton");
        app.Find("notice", e => e.FindAllDescendants().Any(d => AppRun.NameOf(d).Contains("blocked")));
        app.Shot("08-reported-blocked");
    }

    /// <summary>
    /// The only admin leaves naming Grace, who takes the role over with an admin key the relay knows: once the person
    /// is gone, Grace changes a setting of the group and lets in who waited and who comes through the person's link.
    /// </summary>
    private static async Task LeaveHandingOverAsync(AppRun app, SecondDevice grace, string roomId)
    {
        // Rosa asks to join through the person's link and waits; Hedy will come through the same link after the leave.
        app.Click("invite");
        var link = app.Value("invite-text");
        app.Click("CloseButton");
        var rosa = await SecondDevice.CreateAsync("Rosa Parks");
        await rosa.AskToJoinAsync(link);
        app.Click("room-info");
        app.Click("RoomLeave");
        app.Shot("09-leave-confirm");
        app.Click("PrimaryButton");
        app.Choose("successor", "Grace Hopper");
        app.Shot("09b-hand-over");
        app.Click("PrimaryButton");
        app.Gone("room", e => AppRun.NameOf(e).Contains(Steps.Room));
        app.Shot("11-left");
        Exception? last = null;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            try
            {
                var room = await grace.Client.SetRoomSettings(roomId, new Buccanet.Sdk.SettingsEdit(null, null, false, null, null, null));
                Assert.False(room.ShareHistory);
                await SuccessorLetsInAsync(grace, roomId, rosa, link);
                return;
            }
            catch (Buccanet.Sdk.BuccanetException error)
            {
                // Grace's device learns the hand over as it reads the room; until then the relay does not know her as admin.
                last = error;
                await Task.Delay(1000);
            }
        }
        throw new InvalidOperationException("Grace never acted as admin after the hand over.", last);
    }

    /// <summary>
    /// The person's request keys came with the role: Grace lets in Rosa, who waited from before the leave, and Hedy,
    /// who asks through the person's link after it.
    /// </summary>
    private static async Task SuccessorLetsInAsync(SecondDevice grace, string roomId, SecondDevice rosa, string link)
    {
        await grace.ApproveAllAsync(roomId);
        Assert.Equal(roomId, await rosa.JoinedAsync());
        var hedy = await SecondDevice.CreateAsync("Hedy Lamarr");
        await hedy.AskToJoinAsync(link);
        await grace.ApproveAllAsync(roomId);
        Assert.Equal(roomId, await hedy.JoinedAsync());
        AppRun.Note("hand over: Grace let in a request waiting from before the leave and one through the leaver's link after it");
    }
}
