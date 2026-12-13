using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Buccanet.Windows.Features.Gatherings;

/// <summary>
/// An event in a bubble: its title, the date in the person's time zone, the place, who goes, maybe or declined, the
/// person's own answer, and for its author a way to change or cancel it.
/// </summary>
public sealed partial class EventCard : StackPanel
{
    private readonly ChatMessage _message;
    private readonly EventView _event;
    private readonly ShellContext _context;
    private readonly Action<ChatMessage> _changed;

    public EventCard(ChatMessage message, EventView gathering, ShellContext context, RoomInfo? room, Action<ChatMessage> changed)
    {
        _message = message;
        _event = gathering;
        _context = context;
        _changed = changed;
        Spacing = 6;
        MinWidth = 280;
        var info = gathering.Info;
        var title = new TextBlock { Text = info.Title, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextWrapping = TextWrapping.Wrap };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(title, "event-name");
        if (info.Cancelled) title.TextDecorations = global::Windows.UI.Text.TextDecorations.Strikethrough;
        Children.Add(title);
        Children.Add(Line(When(info)));
        if (info.Location is { } place) Children.Add(Line(place));
        if (info.Description is { } about) Children.Add(new TextBlock { Text = about, TextWrapping = TextWrapping.Wrap });
        if (info.Cancelled)
        {
            Children.Add(Line(Strings.Get("EventCancelled")));
            return;
        }
        Children.Add(Answers());
        if (message.Own && room is not null) Children.Add(AuthorActions(room));
        EventReminders.Follow(message);
    }

    private static TextBlock Line(string text) => new() { Text = text, Style = (Style)Application.Current.Resources["SecondaryTextStyle"], TextWrapping = TextWrapping.Wrap };

    /// <summary>The start and end in the person's own time zone and regional format.</summary>
    public static string When(EventInfo info)
    {
        var start = DateTimeOffset.TryParse(info.StartsAt, out var s) ? s.ToLocalTime() : (DateTimeOffset?)null;
        var end = info.EndsAt is { } e && DateTimeOffset.TryParse(e, out var parsed) ? parsed.ToLocalTime() : (DateTimeOffset?)null;
        if (start is not { } from) return "";
        var text = from.ToString("f", Strings.Culture);
        if (end is not { } to) return text;
        return Strings.Format("EventRange", text, to.Date == from.Date ? to.ToString("t", Strings.Culture) : to.ToString("f", Strings.Culture));
    }

    private StackPanel Answers()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(Answer(RsvpAnswer.Going, "EventGoing", _event.Going.Length));
        row.Children.Add(Answer(RsvpAnswer.Maybe, "EventMaybe", _event.Maybe.Length));
        row.Children.Add(Answer(RsvpAnswer.Declined, "EventDeclined", _event.Declined.Length));
        return row;
    }

    private ToggleButton Answer(RsvpAnswer answer, string key, int count)
    {
        var button = new ToggleButton { Content = Strings.Format(key, count), IsChecked = _event.Mine == answer, Style = (Style)Application.Current.Resources["ChipStyle"] };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, key);
        button.Checked += (_, _) => Answer(answer);
        button.Unchecked += (_, _) =>
        {
            if (_event.Mine == answer) Answer(RsvpAnswer.None);
        };
        return button;
    }

    /// <summary>Answers the event; checking the current answer again, or clearing it, takes it back.</summary>
    private void Answer(RsvpAnswer chosen)
    {
        if (chosen == _event.Mine) return;
        _context.Try(async () => _changed(await _context.Session.Client.Rsvp(_message.RoomId, _message.Id, chosen)));
    }

    private StackPanel AuthorActions(RoomInfo room)
    {
        var edit = new HyperlinkButton { Content = Strings.Get("EventEdit") };
        edit.Click += async (_, _) => await EventComposer.ShowAsync(_context, XamlRoot, room, _message, _changed);
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { edit } };
    }
}
