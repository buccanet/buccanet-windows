using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Gatherings;

/// <summary>Asks a poll: a question, 2 to 12 options added and removed in place, one answer or several.</summary>
public sealed class PollComposer
{
    private readonly TextBox _question = new() { Header = Strings.Get("PollQuestion"), MaxLength = 300 };
    private readonly StackPanel _options = new() { Spacing = 8 };
    private readonly Button _add = new() { Content = Strings.Get("PollAddOption") };
    private readonly ToggleSwitch _multiple = new() { Header = Strings.Get("PollMultiple") };
    private readonly ToggleSwitch _deadline = new() { Header = Strings.Get("PollDeadline") };
    private readonly CalendarDatePicker _deadlineDate = new() { Header = Strings.Get("PollClosesOn"), Date = DateTimeOffset.Now.Date.AddDays(1), Visibility = Visibility.Collapsed };
    private readonly TimePicker _deadlineTime = new() { Time = TimeSpan.FromHours(18), MinuteIncrement = 5, Visibility = Visibility.Collapsed };
    private readonly ContentDialog _dialog;

    private PollComposer(XamlRoot root)
    {
        _dialog = new ContentDialog
        {
            Title = Strings.Get("PollTitle"),
            Content = new ScrollViewer { Content = new StackPanel { Spacing = 12, Width = 400, Children = { _question, _options, _add, _multiple, _deadline, _deadlineDate, _deadlineTime } }, MaxHeight = 520 },
            PrimaryButtonText = Strings.Get("PollAsk"),
            CloseButtonText = Strings.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = root,
        };
        _question.TextChanged += (_, _) => Check();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_question, "poll-question");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_deadline, "poll-deadline");
        _add.Click += (_, _) => AddOption();
        _deadline.Toggled += (_, _) =>
        {
            var shown = _deadline.IsOn ? Visibility.Visible : Visibility.Collapsed;
            _deadlineDate.Visibility = shown;
            _deadlineTime.Visibility = shown;
        };
        AddOption();
        AddOption();
    }

    public static async Task ShowAsync(ShellContext context, XamlRoot root, RoomInfo room, Action<ChatMessage> queued)
    {
        var composer = new PollComposer(root);
        if (await composer._dialog.ShowAsync() != ContentDialogResult.Primary) return;
        var options = RoomRules.PollOptions(composer.Written()).ToArray();
        var question = composer._question.Text.Trim();
        var multiple = composer._multiple.IsOn;
        var closesAt = composer.Deadline();
        context.Try(async () => queued(await context.Session.Client.QueuePollClosing(room.RoomId, question, options, multiple, closesAt)));
    }

    /// <summary>When answers stop, from the person's local date and time; none without a deadline.</summary>
    private ulong? Deadline()
    {
        if (!_deadline.IsOn || _deadlineDate.Date is not { } date) return null;
        return TimeLabels.ToUnixMs(date.Date + _deadlineTime.Time);
    }

    private IEnumerable<string> Written() => _options.Children.OfType<Grid>().Select(row => row.Children.OfType<TextBox>().First().Text);

    private void Check()
    {
        _dialog.IsPrimaryButtonEnabled = RoomRules.PollReady(_question.Text, Written());
        _add.IsEnabled = _options.Children.Count < RoomRules.PollMaxOptions;
    }

    private void AddOption()
    {
        var field = new TextBox { PlaceholderText = Strings.Format("PollOption", _options.Children.Count + 1), MaxLength = 100 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(field, $"poll-option-{_options.Children.Count + 1}");
        var remove = new Button { Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 12 }, Style = (Style)Application.Current.Resources["IconButtonStyle"] };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(remove, Strings.Get("PollRemoveOption"));
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(remove, 1);
        row.Children.Add(field);
        row.Children.Add(remove);
        field.TextChanged += (_, _) => Check();
        remove.Click += (_, _) =>
        {
            if (_options.Children.Count <= RoomRules.PollMinOptions) return;
            _options.Children.Remove(row);
            Check();
        };
        _options.Children.Add(row);
        Check();
        field.Focus(FocusState.Programmatic);
    }
}
