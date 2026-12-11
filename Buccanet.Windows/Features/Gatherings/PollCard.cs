using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Gatherings;

/// <summary>
/// A poll in a bubble: options with bars and counts that move to the new values, the person's choice marked, the
/// voters per option in a sheet, and a closed state; its author can close it.
/// </summary>
public sealed partial class PollCard : StackPanel
{
    private readonly ChatMessage _message;
    private readonly PollView _poll;
    private readonly ShellContext _context;
    private readonly Action<ChatMessage> _changed;

    public PollCard(ChatMessage message, PollView poll, ShellContext context, Action<ChatMessage> changed)
    {
        _message = message;
        _poll = poll;
        _context = context;
        _changed = changed;
        Spacing = 8;
        MinWidth = 280;
        Children.Add(new TextBlock { Text = poll.Question, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextWrapping = TextWrapping.Wrap });
        Children.Add(new TextBlock { Text = Strings.Get(poll.Closed ? "PollClosed" : poll.Multiple ? "PollChooseSeveral" : "PollChooseOne"), Style = (Style)Application.Current.Resources["MetaTextStyle"] });
        for (var i = 0; i < poll.Options.Length; i++) Children.Add(Option(i, poll.Options[i]));
        Children.Add(Footer());
    }

    private Button Option(int index, PollOption option)
    {
        var share = RoomRules.PollShare(option.Votes, _poll.Voters);
        var mark = new FontIcon { Glyph = option.Mine ? Glyphs.Check : (_poll.Multiple ? Glyphs.Select : ""), FontSize = 14 };
        var bar = new ProgressBar { Maximum = 1, Value = share, Margin = new Thickness(0, 4, 0, 0) };
        var text = new TextBlock { Text = option.Text, TextWrapping = TextWrapping.Wrap };
        var count = new TextBlock { Text = option.Votes.ToString(Strings.Culture), Style = (Style)Application.Current.Resources["MetaTextStyle"] };
        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(text, 1);
        Grid.SetColumn(count, 2);
        Grid.SetRow(bar, 1);
        Grid.SetColumn(bar, 1);
        Grid.SetColumnSpan(bar, 2);
        grid.Children.Add(mark);
        grid.Children.Add(text);
        grid.Children.Add(count);
        grid.Children.Add(bar);
        var button = new Button { Content = grid, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, IsEnabled = !_poll.Closed };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, Strings.Format(option.Mine ? "PollOptionChosen" : "PollOptionName", option.Text, option.Votes));
        button.Click += (_, _) => Vote(index);
        return button;
    }

    /// <summary>One answer: choosing it again takes it back. Several: each choice toggles.</summary>
    private void Vote(int index)
    {
        var mine = _poll.Options.Select((option, i) => (option, i)).Where(pair => pair.option.Mine).Select(pair => (uint)pair.i).ToHashSet();
        if (_poll.Multiple)
        {
            if (!mine.Remove((uint)index)) mine.Add((uint)index);
        }
        else
        {
            mine = mine.Contains((uint)index) ? [] : [(uint)index];
        }
        _context.Try(async () => _changed(await _context.Session.Client.Vote(_message.RoomId, _message.Id, mine.OrderBy(i => i).ToArray())));
    }

    private StackPanel Footer()
    {
        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var votes = new HyperlinkButton { Content = Strings.Format(_poll.Voters == 1 ? "PollVotesOne" : "PollVotesMany", _poll.Voters) };
        votes.Click += async (_, _) => await ShowVotersAsync();
        footer.Children.Add(votes);
        if (_message.Own && !_poll.Closed)
        {
            var close = new HyperlinkButton { Content = Strings.Get("PollClose") };
            close.Click += (_, _) => _context.Try(async () => _changed(await _context.Session.Client.ClosePoll(_message.RoomId, _message.Id)));
            footer.Children.Add(close);
        }
        return footer;
    }

    private async Task ShowVotersAsync()
    {
        var list = new StackPanel { Spacing = 4, Width = 340 };
        foreach (var option in _poll.Options)
        {
            list.Children.Add(new TextBlock { Text = $"{option.Text} · {option.Votes}", Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], Margin = new Thickness(0, 8, 0, 0) });
            foreach (var voter in option.Voters) list.Children.Add(new TextBlock { Text = voter, Margin = new Thickness(8, 0, 0, 0) });
        }
        await Dialogs.Show(XamlRoot, _poll.Question, new ScrollViewer { Content = list, MaxHeight = 420 });
    }
}
