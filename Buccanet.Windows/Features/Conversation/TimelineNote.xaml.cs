using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>A quiet centred line of the timeline: a date, where unread messages start, or what happened to the room.</summary>
public sealed partial class TimelineNote : UserControl
{
    public TimelineNote() => InitializeComponent();

    protected override Microsoft.UI.Xaml.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new Design.NamedAutomationPeer(this, Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Text);

    /// <param name="ownDeviceId">This device, so its own arrival reads You joined.</param>
    public void Show(TimelineRow row, string ownDeviceId)
    {
        var unread = row is UnreadRow;
        Pill.Visibility = unread ? Visibility.Collapsed : Visibility.Visible;
        UnreadLine.Visibility = unread ? Visibility.Visible : Visibility.Collapsed;
        var text = row switch
        {
            DayRow day => TimeLabels.DayLabel(day.Day, DateTime.Now, Strings.Culture, Strings.Get("Today"), Strings.Get("Yesterday")),
            UnreadRow count => Strings.Format(count.Count == 1 ? "UnreadOne" : "UnreadMany", count.Count),
            SystemRow happened when happened.Message.System is { } system => SystemTexts.Line(system, ownDeviceId),
            _ => "",
        };
        PillText.Text = text;
        UnreadText.Text = text;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, text);
    }
}
