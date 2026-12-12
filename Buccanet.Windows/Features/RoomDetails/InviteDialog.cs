using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Buccanet.Windows.Features.RoomDetails;

/// <summary>An invite link to the room, to copy for a person or to paste to an agent with its command.</summary>
public static class InviteDialog
{
    public static async Task ShowAsync(ShellContext context, XamlRoot root, string roomId)
    {
        string link;
        try
        {
            link = await context.Session.Client.CreateInvite(roomId);
        }
        catch (Exception error)
        {
            context.ShowNotice(Strings.Failure(error));
            return;
        }
        var field = new TextBox { Text = link, IsReadOnly = true, Header = Strings.Get("InviteExplain"), TextWrapping = TextWrapping.Wrap };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(field, "invite-text");
        if (!await Dialogs.Ask(root, Strings.Get("InviteTitle"), field, Strings.Get("InviteCopy"))) return;
        var package = new DataPackage();
        package.SetText(BuccanetFfiMethods.InviteMessage(link));
        Clipboard.SetContent(package);
        context.ShowNotice(Strings.Get("InviteCopied"));
    }
}
