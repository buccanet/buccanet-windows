using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>Steps every scenario shares: a profile, the group, a first message, Grace let in, a room opened.</summary>
public static class Steps
{
    public const string Room = "Launch plan";

    public static void Onboard(AppRun app)
    {
        app.Shot("01-onboarding");
        app.Type("name", "Ada Lovelace");
        app.Click("start");
        app.Find("new-room");
        app.Shot("02-rooms-empty");
    }

    /// <summary>The new group in its three steps: people, then name and photo, then settings.</summary>
    public static void CreateGroup(AppRun app, string title = Room)
    {
        app.Click("new-room");
        app.Find("people");
        app.Shot("03-group-people");
        app.Click("PrimaryButton");
        app.Type("group-title", title);
        app.Shot("04-group-about");
        app.Click("PrimaryButton");
        app.Shot("05-group-settings");
        app.Click("PrimaryButton");
        app.WaitNamed("room-title", title);
        app.WaitNamed("room", title);
        app.Shot("06-room-open");
    }

    public static void Send(AppRun app, string text)
    {
        app.Type("composer", text);
        app.Press(VirtualKeyShort.ENTER, "composer");
        app.WaitNamed("message", text);
    }

    /// <summary>The text shows at once and climbs to sent; the composer is empty again.</summary>
    public static void SendFirstMessage(AppRun app)
    {
        app.Type("composer", "Hello from Windows");
        app.Press(VirtualKeyShort.ENTER, "composer");
        app.WaitNamed("message", "Hello from Windows", "sent");
        Assert.Equal("", app.Value("composer"));
        app.Shot("07-sent");
    }

    /// <summary>Grace asks to join from the invite link and the person lets her in from the room details.</summary>
    public static async Task<(SecondDevice, string)> BringInGraceAsync(AppRun app)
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

    public static void LetIn(AppRun app)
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

    /// <summary>
    /// Opens the direct chat with Grace from her member sheet. Message shows once the person's device holds Grace's
    /// card, which can come a moment after she joined, so the sheet opens again until it does.
    /// </summary>
    public static void OpenChatWithGrace(AppRun app) => OpenChatWith(app, "Grace Hopper");

    /// <summary>Opens the direct chat with a member of the open room from their sheet, once their card is here.</summary>
    public static void OpenChatWith(AppRun app, string name)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            app.Click("room-info");
            app.Click("member", e => AppRun.NameOf(e).Contains(name));
            app.Find("safety-number");
            if (app.TryFind("MemberMessage") is not null)
            {
                app.Click("MemberMessage");
                app.WaitNamed("room-title", name);
                return;
            }
            app.Click("CloseButton");
            Thread.Sleep(1000);
        }
        throw new TimeoutException($"{name}'s card never reached the person's device.");
    }

    /// <summary>A person asks to join the open room from its invite link and is let in, so each holds the other's card.</summary>
    public static async Task<SecondDevice> LetInAsync(AppRun app, string name)
    {
        app.Click("invite");
        var link = app.Value("invite-text");
        app.Click("CloseButton");
        var device = await SecondDevice.CreateAsync(name);
        await device.AskToJoinAsync(link);
        LetIn(app);
        await device.JoinedAsync();
        return device;
    }

    public static void OpenRoom(AppRun app)
    {
        app.Select("room", e => AppRun.NameOf(e).Contains(Room));
        app.WaitNamed("message", "Hello from Windows");
    }
}
