using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.RoomDetails;

/// <summary>
/// Reports a member to the relay's operator with a reason and the person's own words. Reporting blocks nobody: the
/// person chooses to block as well, in the same form.
/// </summary>
public static class ReportDialog
{
    private static readonly ReportReason[] Reasons =
        [ReportReason.Spam, ReportReason.Harassment, ReportReason.SexualContent, ReportReason.Violence, ReportReason.IllegalContent, ReportReason.Other];

    public static async Task ShowAsync(ShellContext context, XamlRoot root, RoomInfo room, MemberInfo member)
    {
        var reasons = new RadioButtons { Header = Strings.Get("ReportReason"), SelectedIndex = 0 };
        foreach (var reason in Reasons) reasons.Items.Add(Strings.Get("Report" + reason));
        var details = new TextBox { Header = Strings.Get("ReportDetails"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 2000, Height = 96 };
        var block = new CheckBox { Content = Strings.Format("ReportAlsoBlock", member.Name), IsEnabled = member.PersonId is not null };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(block, "report-block");
        var note = new TextBlock { Text = Strings.Get("ReportNote"), Style = (Style)Application.Current.Resources["SecondaryTextStyle"], TextWrapping = TextWrapping.Wrap };
        var body = new StackPanel { Spacing = 12, Width = 380, Children = { note, reasons, details, block } };
        if (!await Dialogs.Ask(root, Strings.Format("ReportTitle", member.Name), body, Strings.Get("ReportSend"), destructive: true)) return;
        var report = new Report(room.RoomId, member.PersonId ?? member.DeviceId, Reasons[Math.Max(0, reasons.SelectedIndex)], details.Text.Trim().Length == 0 ? null : details.Text.Trim(), []);
        context.Try(async () =>
        {
            await context.Session.Client.Report(report);
            if (block.IsChecked == true && member.PersonId is { } person) await context.Session.Client.Block(person);
            context.ShowNotice(Strings.Get(block.IsChecked == true ? "ReportSentBlocked" : "ReportSent"));
        });
    }
}
