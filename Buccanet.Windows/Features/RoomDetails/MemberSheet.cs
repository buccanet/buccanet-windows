using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.RoomDetails;

/// <summary>
/// A member of the room: who it is, the safety number in 12 groups to compare and mark as verified, a direct chat,
/// and the actions the person's role allows; Block and Report stay distinct, each confirmed in the app.
/// </summary>
public static class MemberSheet
{
    public static async Task ShowAsync(ShellContext context, XamlRoot root, RoomInfo room, MemberInfo member, Action<string> openRoom)
    {
        var body = new StackPanel { Spacing = 12, Width = 380 };
        var picture = new PersonPicture { DisplayName = member.Name, Width = 72, Height = 72, ProfilePicture = await Pictures.Photo(context.Session, member.Photo) };
        body.Children.Add(picture);
        body.Children.Add(Text(Strings.Get(member.Kind == DeviceKind.Agent ? "MemberAgent" : "MemberPerson") + (member.Admin ? " · " + Strings.Get("MemberAdmin") : ""), "SecondaryTextStyle"));
        var dialog = new ContentDialog { Title = member.Name, Content = new ScrollViewer { Content = body, MaxHeight = 560 }, CloseButtonText = Strings.Get("Close"), XamlRoot = root };
        if (!member.Own) await AddSafety(context, body, member);
        AddActions(context, dialog, body, room, member, openRoom);
        await dialog.ShowAsync();
    }

    internal static async Task AddSafety(ShellContext context, StackPanel body, MemberInfo member)
    {
        string number;
        try
        {
            number = await context.Session.Client.SafetyNumber(member.DeviceId);
        }
        catch (Exception)
        {
            return;
        }
        body.Children.Add(Text(Strings.Get("SafetyNumber"), "BodyStrongTextBlockStyle"));
        body.Children.Add(Text(Strings.Format("SafetyExplain", member.Name), "SecondaryTextStyle"));
        var digits = new TextBlock { Text = RoomRules.SafetyGroups(number), FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"), FontSize = 18, IsTextSelectionEnabled = true, LineHeight = 28 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(digits, "safety-number");
        body.Children.Add(digits);
        var verified = new ToggleSwitch { Header = Strings.Get("SafetyVerified"), IsOn = member.Verified };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(verified, "safety-verified");
        verified.Toggled += (_, _) => context.Try(() => context.Session.Client.SetVerified(member.DeviceId, verified.IsOn));
        body.Children.Add(verified);
    }

    private static void AddActions(ShellContext context, ContentDialog dialog, StackPanel body, RoomInfo room, MemberInfo member, Action<string> openRoom)
    {
        var client = context.Session.Client;
        if (member.Own) return;
        if (member.PersonId is { } person) body.Children.Add(Action(Glyphs.Send, "MemberMessage", async () =>
        {
            var direct = await client.OpenDirect(person);
            await context.Session.RefreshRoomsAsync();
            dialog.Hide();
            openRoom(direct.RoomId);
        }));
        body.Children.Add(Action(Glyphs.Muted, member.Silenced ? "MemberUnsilence" : "MemberSilence", () => client.SetMemberSilenced(room.RoomId, member.DeviceId, !member.Silenced)));
        if (room.Admin && RoomListPreview.IsGroup(room))
        {
            body.Children.Add(Action(Glyphs.People, member.Admin ? "MemberDismissAdmin" : "MemberMakeAdmin", () => client.SetAdmin(room.RoomId, member.DeviceId, !member.Admin)));
            body.Children.Add(Action(Glyphs.Leave, "MemberRemove", async () =>
            {
                if (await Confirm(dialog, Strings.Format("MemberRemoveBody", member.Name))) await client.RemoveMember(room.RoomId, member.DeviceId);
            }));
        }
        if (member.PersonId is { } blocked) body.Children.Add(Action(Glyphs.Block, "MemberBlock", async () =>
        {
            if (await Confirm(dialog, Strings.Format("MemberBlockBody", member.Name))) await client.Block(blocked);
        }));
        body.Children.Add(Action(Glyphs.Report, "MemberReport", async () =>
        {
            dialog.Hide();
            await ReportDialog.ShowAsync(context, body.XamlRoot, room, member);
        }));

        Button Action(string glyph, string key, Func<Task> run)
        {
            var button = new Button
            {
                Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { new FontIcon { Glyph = glyph, FontSize = 16 }, new TextBlock { Text = Strings.Get(key) } } },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, key);
            button.Click += (_, _) => context.Try(run);
            return button;
        }
    }

    /// <summary>A confirmation inside the open sheet, which says what happens before it happens.</summary>
    private static async Task<bool> Confirm(ContentDialog sheet, string body)
    {
        var root = sheet.XamlRoot;
        sheet.Hide();
        return await Dialogs.Ask(root, Strings.Get("ConfirmTitle"), new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap }, Strings.Get("Confirm"), destructive: true);
    }

    private static TextBlock Text(string text, string style) =>
        new() { Text = text, Style = (Style)Application.Current.Resources[style], TextWrapping = TextWrapping.Wrap };
}
