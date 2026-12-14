using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>
/// The invitations from people who are not contacts: who invites, to which room or to a direct chat, with Accept,
/// which asks to join, and Decline. The list follows answers and new invitations while it is open.
/// </summary>
public sealed class InvitationsDialog
{
    private readonly ShellContext _context;
    private readonly StackPanel _rows = new() { Spacing = 12, Width = 420 };

    private InvitationsDialog(ShellContext context) => _context = context;

    public static async Task ShowAsync(ShellContext context, XamlRoot root)
    {
        var dialog = new InvitationsDialog(context);
        dialog.Render();
        context.Session.InvitationsChanged += dialog.Render;
        await Dialogs.Show(root, Strings.Get("Invitations"), new ScrollViewer { Content = dialog._rows, MaxHeight = 480 });
        context.Session.InvitationsChanged -= dialog.Render;
    }

    private void Render()
    {
        _rows.Children.Clear();
        if (_context.Session.Invitations.Count == 0)
        {
            _rows.Children.Add(new TextBlock { Text = Strings.Get("InvitationsNone"), Style = (Style)Application.Current.Resources["SecondaryTextStyle"] });
            return;
        }
        foreach (var invitation in _context.Session.Invitations.ToList()) _rows.Children.Add(Row(invitation));
    }

    private StackPanel Row(Invitation invitation)
    {
        var line = invitation.Direct
            ? Strings.Format("InvitationDirect", invitation.Name)
            : Strings.Format("InvitationRoom", invitation.Name, invitation.Title ?? Strings.Get("InvitationUnnamedRoom"));
        var text = new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetAutomationId(text, "invitation");
        var accept = Answer("InvitationAccept", invitation, accept: true, line);
        accept.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        var decline = Answer("InvitationDecline", invitation, accept: false, line);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { accept, decline } };
        return new StackPanel { Spacing = 6, Children = { text, buttons } };
    }

    private Button Answer(string key, Invitation invitation, bool accept, string line)
    {
        var button = new Button { Content = Strings.Get(key) };
        AutomationProperties.SetAutomationId(button, accept ? "invitation-accept" : "invitation-decline");
        AutomationProperties.SetName(button, $"{Strings.Get(key)}: {line}");
        button.Click += (_, _) => _context.Try(() => _context.Session.AnswerAsync(invitation, accept));
        return button;
    }
}
