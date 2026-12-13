using Buccanet.Sdk;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.RoomDetails;

/// <summary>
/// The invite links this device made for the room that still work, each with its end date and a Revoke button for
/// admins. Whoever opens a revoked link is told it no longer works.
/// </summary>
public sealed partial class RoomDetailsDialog
{
    private StackPanel InviteLinks()
    {
        var panel = Section("RoomInviteLinks");
        var rows = new StackPanel { Spacing = 8 };
        panel.Children.Add(rows);
        _ = FillInviteLinksAsync(rows);
        return panel;
    }

    private async Task FillInviteLinksAsync(StackPanel rows)
    {
        InviteLinkInfo[] links;
        try
        {
            links = await Session.Client.InviteLinks(_room.RoomId);
        }
        catch (Exception error)
        {
            rows.Children.Add(Secondary(Strings.Failure(error)));
            return;
        }
        rows.Children.Clear();
        if (links.Length == 0) rows.Children.Add(Secondary(Strings.Get("RoomInviteLinksNone")));
        foreach (var link in links) rows.Children.Add(InviteRow(link, rows));
    }

    private Grid InviteRow(InviteLinkInfo link, StackPanel rows)
    {
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var until = InviteSummary.ExpiresAt(link.ExpiresAt) is { } at ? Strings.Format("JoinExpires", at.ToLocalTime().ToString("f", Strings.Culture)) : "";
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = link.Link, TextTrimming = TextTrimming.CharacterEllipsis, IsTextSelectionEnabled = true });
        if (until.Length > 0) text.Children.Add(new TextBlock { Text = until, Style = (Style)Application.Current.Resources["MetaTextStyle"] });
        row.Children.Add(text);
        var revoke = Button("InviteRevoke", async () =>
        {
            await Session.Client.RevokeInvite(_room.RoomId, link.InviteId);
            await FillInviteLinksAsync(rows);
        });
        AutomationProperties.SetName(revoke, Strings.Format("InviteRevokeName", until.Length > 0 ? until : link.Link));
        Grid.SetColumn(revoke, 1);
        row.Children.Add(revoke);
        return row;
    }

    private static TextBlock Secondary(string text) =>
        new() { Text = text, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["SecondaryTextStyle"] };
}
