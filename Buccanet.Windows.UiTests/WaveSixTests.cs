using System.Runtime.InteropServices;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Buccanet.Windows.UiTests;

/// <summary>Wave 6 on screen: a contact shared from the attach menu, the people picker with its chips, keyboard
/// navigation, right to left layout, and high contrast when the runner lets the test turn it on.</summary>
public sealed class WaveSixTests
{
    [Fact]
    public async Task SharingKeyboardAndLayouts()
    {
        string data;
        using (var scene = await Scene.StartAsync("w6-"))
        {
            var app = scene.App;
            data = scene.Data;
            AddGraceAsContact(app);
            ShareContact(app);
            PeopleChips(app);
            Keyboard(app);
        }
        RightToLeft(data);
        HighContrast(data);
    }

    /// <summary>The person adds Grace from the banner of a direct chat with her.</summary>
    private static void AddGraceAsContact(AppRun app)
    {
        app.Click("room-info");
        app.Click("member", e => AppRun.NameOf(e).Contains("Grace"));
        app.Click("MemberMessage");
        app.Click("stranger-add");
        app.Gone("stranger-add");
        Steps.OpenRoom(app);
    }

    private static void ShareContact(AppRun app)
    {
        app.Click("attach");
        app.Click("AttachContact");
        app.Choose("people", "Grace Hopper");
        app.Shot("01-share-contact");
        app.Click("PrimaryButton");
        app.WaitNamed("contact-name", "Grace Hopper");
        app.Shot("02-contact-shared");
    }

    /// <summary>Choosing people for a new group shows each as a chip that takes them out again.</summary>
    private static void PeopleChips(AppRun app)
    {
        app.Click("new-room");
        app.Choose("people", "Grace Hopper");
        app.WaitNamed("person-chip", "Grace");
        app.Shot("03-people-chips");
        app.Click("person-chip");
        app.Gone("person-chip");
        app.Click("CloseButton");
    }

    /// <summary>Ctrl+N opens a new group and Escape closes it; Alt+Down moves to the next room.</summary>
    private static void Keyboard(AppRun app)
    {
        app.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_N);
        app.Find("people");
        app.Press(VirtualKeyShort.ESCAPE);
        app.Gone("people");
        var before = AppRun.NameOf(app.Find("room-title"));
        app.Chord(VirtualKeyShort.ALT, VirtualKeyShort.DOWN);
        app.Find("room-title", e => AppRun.NameOf(e) != before);
        app.Press(VirtualKeyShort.TAB);
        app.Shot("04-keyboard");
    }

    /// <summary>In a right to left language the panes mirror: the room list moves to the right.</summary>
    private static void RightToLeft(string data)
    {
        using var app = AppRun.Start(data, "Light", "ar-SA");
        app.Prefix = "w6-";
        var search = app.Find("search").BoundingRectangle;
        var window = app.Window.BoundingRectangle;
        Assert.True(search.Left > window.Left + window.Width / 2, "The room list sits on the right in a right to left language.");
        app.Shot("05-right-to-left");
    }

    /// <summary>High contrast through the system setting, when the runner allows the test to turn it on.</summary>
    private static void HighContrast(string data)
    {
        if (!SystemContrast.Set(true))
        {
            AppRun.Note("high contrast: the runner refused the system setting");
            return;
        }
        try
        {
            using var app = AppRun.Start(data);
            app.Prefix = "w6-";
            Steps.OpenRoom(app);
            app.Shot("06-high-contrast");
            AppRun.Note("high contrast: the app ran under the system's high contrast theme");
        }
        finally
        {
            SystemContrast.Set(false);
        }
    }
}

/// <summary>Turns the system's high contrast theme on or off, as the person does in Settings.</summary>
internal static class SystemContrast
{
    private const uint SetHighContrast = 0x0043;
    private const uint HighContrastOn = 0x1;
    private const uint SendChange = 0x2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct HighContrastInfo
    {
        public uint Size;
        public uint Flags;
        public IntPtr Scheme;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint parameter, ref HighContrastInfo value, uint update);

    public static bool Set(bool on)
    {
        var info = new HighContrastInfo { Size = (uint)Marshal.SizeOf<HighContrastInfo>(), Flags = on ? HighContrastOn : 0 };
        var set = SystemParametersInfo(SetHighContrast, info.Size, ref info, SendChange);
        Thread.Sleep(2000);
        return set;
    }
}
