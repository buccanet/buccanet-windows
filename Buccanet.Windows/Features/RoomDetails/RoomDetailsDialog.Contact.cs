using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Conversation;
using Buccanet.Windows.Features.Rooms;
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

    /// <summary>The other person of a direct chat, once their device is in it; before, the chat knows only who they are.</summary>
    private MemberInfo? Peer => _room.Members.FirstOrDefault(member => !member.Own);

    private void RenderContactInfo()
    {
        _body.Children.Add(Contact(Peer));
        _body.Children.Add(Personal());
        _body.Children.Add(ChatSettings());
        _body.Children.Add(SharedSection());
        _body.Children.Add(LeaveButton());
    }

    /// <summary>
    /// The other person: photo and name from the chat itself, then the safety number and Report once their device is
    /// in the chat, and Block, which needs only who they are.
    /// </summary>
    private StackPanel Contact(MemberInfo? peer)
    {
        var title = RoomNames.Of(_room);
        var picture = new PersonPicture { DisplayName = title, Width = 96, Height = 96 };
        _ = LoadPeerPhotoAsync(picture);
        var name = new TextBlock { Text = title, Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"], HorizontalAlignment = HorizontalAlignment.Center };
        AutomationProperties.SetAutomationId(name, "contact-info-name");
        var panel = new StackPanel { Spacing = 8, Children = { picture, name } };
        if (peer is not null)
        {
            var safety = new StackPanel { Spacing = 8 };
            _ = MemberSheet.AddSafety(_context, safety, peer);
            panel.Children.Add(safety);
            panel.Children.Add(Button("MemberReport", async () =>
            {
                var root = _dialog.XamlRoot;
                _dialog.Hide();
                await ReportDialog.ShowAsync(_context, root, _room, peer);
            }));
        }
        if (_room.Peer is { } person) panel.Children.Add(Button("MemberBlock", () => BlockAsync(title, person)));
        return panel;
    }

    private async Task LoadPeerPhotoAsync(PersonPicture picture) => picture.ProfilePicture = await Pictures.Room(Session, _room);

    private async Task BlockAsync(string name, string person)
    {
        var root = _dialog.XamlRoot;
        _dialog.Hide();
        var body = new TextBlock { Text = Strings.Format("MemberBlockBody", name), TextWrapping = TextWrapping.Wrap };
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
        disappearing.SelectionChanged += (_, _) => ApplyChange(RoomRules.DisappearingChoices[Math.Max(0, disappearing.SelectedIndex)], _room.DisappearingSecs, SettingsEdits.Disappearing);
        panel.Children.Add(disappearing);
        return panel;
    }
}
