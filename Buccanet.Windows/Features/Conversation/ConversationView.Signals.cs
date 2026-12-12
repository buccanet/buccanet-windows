using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// What the room signals around its messages: the status line (recording, typing, online, else the members), a calm
/// banner in a direct chat with someone who is not a contact, and a jump to the first unread mention.
/// </summary>
public sealed partial class ConversationView
{
    /// <summary>The line under the title; it keeps its height whatever it says, so the header never moves.</summary>
    private void ShowSubtitle(RoomInfo room)
    {
        var status = Typing.Status(Session.Client.Activity(room.RoomId), room);
        var names = status.Names;
        RoomSubtitle.Text = status.Kind switch
        {
            StatusKind.Recording => Strings.Format(names.Count == 1 ? "RecordingOne" : "RecordingMany", names[0], names.Count),
            StatusKind.Typing => names.Count switch
            {
                1 => Strings.Format("TypingOne", names[0]),
                2 => Strings.Format("TypingTwo", names[0], names[1]),
                _ => Strings.Format("TypingMany", names.Count),
            },
            StatusKind.Online => Strings.Get("StatusOnline"),
            _ => string.Join(", ", room.Members.Select(member => member.Own ? Strings.Get("You") : member.Name).Distinct()),
        };
    }

    private void ShowStranger(RoomInfo room)
    {
        StrangerBar.IsOpen = room.Stranger;
        if (!room.Stranger) return;
        var name = NameOf(room);
        StrangerBar.Title = Strings.Get("StrangerTitle");
        StrangerBar.Message = Strings.Format("StrangerBody", name);
    }

    private static string NameOf(RoomInfo room) => Core.RoomDirectory.DisplayName(room) ?? Strings.Get("UntitledRoom");

    private void OnStrangerAdd(object sender, RoutedEventArgs e)
    {
        if (Room?.Peer is { } person) Context.Try(() => Session.Client.AddContact(person));
    }

    /// <summary>Blocking says what it does first, and offers to report as well.</summary>
    private async void OnStrangerBlock(object sender, RoutedEventArgs e)
    {
        if (Room is not { Peer: { } person } room) return;
        var name = NameOf(room);
        var report = new CheckBox { Content = Strings.Get("StrangerAlsoReport") };
        var body = new StackPanel { Spacing = 12, Children = { new TextBlock { Text = Strings.Format("MemberBlockBody", name), TextWrapping = TextWrapping.Wrap }, report } };
        if (!await Dialogs.Ask(XamlRoot, Strings.Format("StrangerBlockTitle", name), body, Strings.Get("MemberBlock"), destructive: true)) return;
        Context.Try(async () =>
        {
            if (report.IsChecked == true) await Session.Client.Report(new Report(room.RoomId, person, ReportReason.Spam, null, []));
            await Session.Client.Block(person);
            Context.ShowNotice(Strings.Get(report.IsChecked == true ? "ReportSentBlocked" : "BlockedNotice"));
        });
    }

    private void ShowMentions(RoomInfo room)
    {
        var shown = room.UnreadMentions > 0 && room.FirstUnreadMention is not null;
        MentionButton.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        MentionCount.Value = (int)room.UnreadMentions;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(MentionButton, Strings.Format("MentionJumpName", room.UnreadMentions));
    }

    private async void OnUnreadMention(object sender, RoutedEventArgs e)
    {
        if (Room?.FirstUnreadMention is { } messageId) await RevealAsync(messageId);
    }
}
