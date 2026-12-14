using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Conversation;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.RoomDetails;

/// <summary>
/// Contact info, for a direct chat: the other person's profile with the safety number to verify, Report and Block,
/// then the person's own choices for the chat, disappearing messages and Delete chat. No members list and no admin
/// marks: two people talk here.
/// </summary>
public sealed partial class RoomDetailsDialog
{
    private bool IsGroup => RoomListPreview.IsGroup(_room);

    private MemberInfo? Peer => IsGroup ? null : _room.Members.FirstOrDefault(member => !member.Own);

    private void RenderContactInfo(MemberInfo peer)
    {
        _body.Children.Add(Contact(peer));
        _body.Children.Add(Personal());
        _body.Children.Add(ChatSettings());
        _body.Children.Add(SharedSection());
        _body.Children.Add(LeaveButton());
    }

    private StackPanel Contact(MemberInfo peer)
    {
        var picture = new PersonPicture { DisplayName = peer.Name, Width = 96, Height = 96 };
        _ = LoadPeerPhotoAsync(picture, peer);
        var name = new TextBlock { Text = peer.Name, Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"], HorizontalAlignment = HorizontalAlignment.Center };
        AutomationProperties.SetAutomationId(name, "contact-info-name");
        var safety = new StackPanel { Spacing = 8 };
        _ = MemberSheet.AddSafety(_context, safety, peer);
        var panel = new StackPanel { Spacing = 8, Children = { picture, name, safety } };
        panel.Children.Add(Button("MemberReport", async () =>
        {
            var root = _dialog.XamlRoot;
            _dialog.Hide();
            await ReportDialog.ShowAsync(_context, root, _room, peer);
        }));
        if (peer.PersonId is { } person) panel.Children.Add(Button("MemberBlock", () => BlockAsync(peer, person)));
        return panel;
    }

    private async Task LoadPeerPhotoAsync(PersonPicture picture, MemberInfo peer) => picture.ProfilePicture = await Pictures.Photo(Session, peer.Photo);

    private async Task BlockAsync(MemberInfo peer, string person)
    {
        var root = _dialog.XamlRoot;
        _dialog.Hide();
        var body = new TextBlock { Text = Strings.Format("MemberBlockBody", peer.Name), TextWrapping = TextWrapping.Wrap };
        if (await Dialogs.Ask(root, Strings.Get("ConfirmTitle"), body, Strings.Get("MemberBlock"), destructive: true)) await Session.Client.Block(person);
    }

    /// <summary>Disappearing messages, which either person of a direct chat sets.</summary>
    private StackPanel ChatSettings()
    {
        var panel = Section("RoomDisappearing");
        var disappearing = new RadioButtons { MaxColumns = 2 };
        AutomationProperties.SetAutomationId(disappearing, "disappearing-choice");
        foreach (var secs in RoomRules.DisappearingChoices) disappearing.Items.Add(SystemTexts.Disappearing(secs));
        disappearing.SelectedIndex = Math.Max(0, Array.IndexOf(RoomRules.DisappearingChoices, _room.DisappearingSecs));
        disappearing.SelectionChanged += (_, _) => Apply(new SettingsEdit(null, RoomRules.DisappearingChoices[Math.Max(0, disappearing.SelectedIndex)], null));
        panel.Children.Add(disappearing);
        return panel;
    }
}
