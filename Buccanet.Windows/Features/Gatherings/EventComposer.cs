using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Gatherings;

/// <summary>
/// Proposes an event, or changes or cancels one the person proposed: a title, a start and an optional end with the
/// app's own date and time pickers, a place and a description.
/// </summary>
public static class EventComposer
{
    public static async Task ShowAsync(ShellContext context, XamlRoot root, RoomInfo room, ChatMessage? editing, Action<ChatMessage> queued)
    {
        var info = editing?.Event?.Info;
        var start = info is null ? DateTime.Now.Date.AddDays(1).AddHours(18) : Local(info.StartsAt);
        var end = info?.EndsAt is { } endText ? Local(endText) : (DateTime?)null;
        var title = new TextBox { Header = Strings.Get("EventName"), Text = info?.Title ?? "", MaxLength = 200 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(title, "event-title");
        var startDate = new CalendarDatePicker { Header = Strings.Get("EventStarts"), Date = start.Date };
        var startTime = new TimePicker { Time = start.TimeOfDay, MinuteIncrement = 5 };
        var hasEnd = new ToggleSwitch { Header = Strings.Get("EventHasEnd"), IsOn = end is not null };
        var endDate = new CalendarDatePicker { Header = Strings.Get("EventEnds"), Date = (end ?? start.AddHours(1)).Date };
        var endTime = new TimePicker { Time = (end ?? start.AddHours(1)).TimeOfDay, MinuteIncrement = 5 };
        var location = new TextBox { Header = Strings.Get("EventLocation"), Text = info?.Location ?? "", MaxLength = 200 };
        var description = new TextBox { Header = Strings.Get("EventDescription"), Text = info?.Description ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 1000 };
        var endPanel = new StackPanel { Spacing = 8, Children = { endDate, endTime }, Visibility = hasEnd.IsOn ? Visibility.Visible : Visibility.Collapsed };
        hasEnd.Toggled += (_, _) => endPanel.Visibility = hasEnd.IsOn ? Visibility.Visible : Visibility.Collapsed;
        var dialog = new ContentDialog
        {
            Title = Strings.Get(editing is null ? "EventTitle" : "EventEditTitle"),
            Content = new ScrollViewer { Content = new StackPanel { Spacing = 12, Width = 400, Children = { title, startDate, startTime, hasEnd, endPanel, location, description } }, MaxHeight = 560 },
            PrimaryButtonText = Strings.Get(editing is null ? "EventPropose" : "Save"),
            CloseButtonText = Strings.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = root,
        };
        if (editing is not null) dialog.SecondaryButtonText = Strings.Get("EventCancel");
        dialog.IsPrimaryButtonEnabled = title.Text.Trim().Length > 0;
        title.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = title.Text.Trim().Length > 0;
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.None) return;
        var startsAt = Moment(startDate.Date ?? new DateTimeOffset(start.Date), startTime.Time)!;
        var endsAt = hasEnd.IsOn ? Moment(endDate.Date, endTime.Time) : null;
        var gathering = new EventInfo(title.Text.Trim(), startsAt, endsAt, Blank(location.Text), Blank(description.Text), result == ContentDialogResult.Secondary);
        context.Try(async () =>
        {
            var client = context.Session.Client;
            queued(editing is null ? await client.QueueEvent(room.RoomId, gathering) : await client.UpdateEvent(room.RoomId, editing.Id, gathering));
        });
    }

    private static DateTime Local(string at) => DateTimeOffset.TryParse(at, out var moment) ? moment.ToLocalTime().DateTime : DateTime.Now;

    /// <summary>An RFC 3339 instant from the person's local date and time.</summary>
    private static string? Moment(DateTimeOffset? date, TimeSpan time) =>
        date is { } day ? new DateTimeOffset(day.Date + time, TimeZoneInfo.Local.GetUtcOffset(day.Date + time)).ToString("yyyy-MM-ddTHH:mm:sszzz") : null;

    private static string? Blank(string text) => text.Trim().Length == 0 ? null : text.Trim();
}
