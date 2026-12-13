using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>
/// Joining from an invite link: once the link is pasted, the group shows as the link describes it, with its name, how
/// many are in it, how the person gets in and until when the link works, so they recognize it before asking. An
/// expired or revoked link says so in a sentence the person can act on.
/// </summary>
public sealed class JoinDialog
{
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(300);
    private readonly Session _session;
    private readonly ContentDialog _dialog;
    private readonly TextBox _link = new() { AcceptsReturn = false, TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _summary = new() { Spacing = 8 };
    private int _edits;
    private (string Link, RoomPreview Seen)? _shown;

    private JoinDialog(Session session, XamlRoot root)
    {
        _session = session;
        _link.Header = Strings.Get("InviteLink");
        AutomationProperties.SetAutomationId(_link, "join-link");
        _link.TextChanged += async (_, _) => await LookUpAsync();
        _dialog = new ContentDialog
        {
            Title = Strings.Get("JoinRoom"),
            Content = new StackPanel { Spacing = 16, MinWidth = 400, Children = { _link, _summary } },
            PrimaryButtonText = Strings.Get("AskToJoin"),
            CloseButtonText = Strings.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
            XamlRoot = root,
        };
    }

    /// <summary>
    /// Shows the dialog; the link and what the relay said about it once the person asks to join, or to open a room they
    /// are in already, else null.
    /// </summary>
    public static async Task<(string Link, RoomPreview Seen)?> ShowAsync(Session session, XamlRoot root)
    {
        var dialog = new JoinDialog(session, root);
        return await dialog._dialog.ShowAsync() == ContentDialogResult.Primary ? dialog._shown : null;
    }

    /// <summary>Looks the link up once typing settles, dropping answers a newer edit made stale.</summary>
    private async Task LookUpAsync()
    {
        var edit = ++_edits;
        _shown = null;
        _dialog.IsPrimaryButtonEnabled = false;
        _summary.Children.Clear();
        var link = _link.Text.Trim();
        if (!InviteSummary.Worth(link)) return;
        await Task.Delay(Settle);
        if (edit != _edits) return;
        try
        {
            var seen = await _session.Client.PreviewInvite(link);
            if (edit != _edits) return;
            Show(seen);
            _shown = (link, seen);
            _dialog.PrimaryButtonText = Strings.Get(seen.Joined ? "JoinOpenRoom" : seen.Approval ? "AskToJoin" : "JoinNow");
            _dialog.IsPrimaryButtonEnabled = true;
        }
        catch (Exception error)
        {
            if (edit == _edits) _summary.Children.Add(Refusal(error));
        }
    }

    /// <summary>The group as the link describes it, and what joining means.</summary>
    private void Show(RoomPreview seen)
    {
        var name = string.IsNullOrWhiteSpace(seen.Title) ? Strings.Get("JoinUnnamedGroup") : seen.Title;
        var group = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        group.Children.Add(new PersonPicture { DisplayName = name, Width = 40, Height = 40 });
        group.Children.Add(Lines(name, Strings.Format(InviteSummary.MembersKey(seen.MemberCount), seen.MemberCount), "join-name", "join-members"));
        _summary.Children.Add(group);
        if (seen.Joined)
        {
            _summary.Children.Add(Detail(Glyphs.People, Strings.Get("JoinAlreadyIn"), Strings.Get("JoinAlreadyInDetail"), "join-already"));
            return;
        }
        var door = InviteSummary.DoorKey(seen.Approval);
        _summary.Children.Add(Detail(Glyphs.People, Strings.Get(door), Strings.Get(door + "Detail"), "join-door"));
        if (InviteSummary.ExpiresAt(seen.ExpiresAt) is { } until)
        {
            var text = Strings.Format("JoinExpires", until.ToLocalTime().ToString("f", Strings.Culture));
            _summary.Children.Add(Detail(Glyphs.Clock, text, "", "join-expires"));
        }
        _summary.Children.Add(new TextBlock { Text = Strings.Get("JoinNote"), TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["NoteTextStyle"], TextAlignment = TextAlignment.Left });
    }

    private static StackPanel Detail(string glyph, string title, string detail, string id)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 16, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(12, 2, 12, 0) });
        row.Children.Add(Lines(title, detail, id, null));
        return row;
    }

    /// <summary>A title over its detail; each line carries its own automation id, since a panel has no peer.</summary>
    private static StackPanel Lines(string title, string detail, string titleId, string? detailId)
    {
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 340 };
        var top = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] };
        AutomationProperties.SetAutomationId(top, titleId);
        lines.Children.Add(top);
        if (detail.Length == 0) return lines;
        var bottom = new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["SecondaryTextStyle"] };
        if (detailId is not null) AutomationProperties.SetAutomationId(bottom, detailId);
        lines.Children.Add(bottom);
        return lines;
    }

    /// <summary>Why the link leads nowhere, in a sentence the person can act on.</summary>
    private static InfoBar Refusal(Exception error)
    {
        var message = Failures.Code(error) == Failures.NotFound ? Strings.Get("JoinLinkUnknown") : Strings.Failure(error);
        var bar = new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Error, Message = message };
        AutomationProperties.SetAutomationId(bar, "join-refusal");
        return bar;
    }
}
