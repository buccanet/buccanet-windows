using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using TextRange = Buccanet.Sdk.TextRange;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace Buccanet.Windows.Features.Search;

/// <summary>Search results in sections for rooms, contacts and messages, with the matching words highlighted.</summary>
public sealed partial class SearchResultsView : UserControl
{
    private const int MessagesShown = 60;
    private const int ExcerptLead = 30;

    public SearchResultsView()
    {
        InitializeComponent();
        ShowKinds();
    }

    /// <summary>The content the person filters on: everything (null), or photos and videos, files, voice, links, polls.</summary>
    public SharedKind? Kind { get; private set; }

    public event Action? KindChanged;

    private void ShowKinds()
    {
        KindChips.Children.Clear();
        AddKind(null, Strings.Get("FilterAll"));
        foreach (var kind in RoomDetails.SharedContent.Kinds) AddKind(kind, RoomDetails.SharedContent.Label(kind));
    }

    private void AddKind(SharedKind? kind, string label)
    {
        var chip = new Microsoft.UI.Xaml.Controls.Primitives.ToggleButton { Content = label, IsChecked = Kind == kind, Style = Shared("ChipStyle") };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(chip, "kind-" + (kind?.ToString() ?? "All"));
        chip.Click += (_, _) =>
        {
            Kind = kind;
            ShowKinds();
            KindChanged?.Invoke();
        };
        KindChips.Children.Add(chip);
    }

    public event Action<string, string?>? RoomChosen;
    public event Action<string>? ContactChosen;

    public void Show(SearchResults results, Session session)
    {
        Sections.Children.Clear();
        if (results.Rooms.Length + results.Contacts.Length + results.Messages.Length == 0)
        {
            Sections.Children.Add(new TextBlock { Text = Strings.Get("SearchNothing"), Style = Shared("SecondaryTextStyle"), Margin = new Thickness(8, 16, 8, 0) });
            return;
        }
        Section("SearchRooms", results.Rooms, room => Row(RoomDirectory.DisplayName(room) ?? Strings.Get("UntitledRoom"), null, () => RoomChosen?.Invoke(room.RoomId, null)));
        Section("SearchContacts", results.Contacts, contact => Row(contact.Name, null, () => ContactChosen?.Invoke(contact.PersonId)));
        Section("SearchMessages", results.Messages.Take(MessagesShown).ToArray(), hit => MessageRow(hit, session));
    }

    private void Section<T>(string key, T[] items, Func<T, UIElement> row)
    {
        if (items.Length == 0) return;
        Sections.Children.Add(new TextBlock { Text = Strings.Get(key), Style = Shared("BodyStrongTextBlockStyle"), Margin = new Thickness(8, 12, 8, 4) });
        foreach (var item in items) Sections.Children.Add(row(item));
    }

    private UIElement MessageRow(SearchHit hit, Session session)
    {
        var room = session.Rooms.Find(hit.Message.RoomId);
        var roomName = room is null ? "" : RoomDirectory.DisplayName(room) ?? Strings.Get("UntitledRoom");
        var when = TimeLabels.Local(hit.Message.At) is { } at ? TimeLabels.RoomTime(at, DateTime.Now, Strings.Culture, Strings.Get("Yesterday")) : "";
        var title = $"{hit.Message.AuthorName} · {roomName}";
        void Open() => RoomChosen?.Invoke(hit.Message.RoomId, hit.Message.Id);
        if (room?.Locked == true) return Row(title, Excerpt(Strings.Get("PreviewLocked"), []), Open, when);
        return Row(title, Excerpt(hit.Message.Text, hit.Ranges), Open, when);
    }

    private static Button Row(string title, TextBlock? excerpt, Action chosen, string when = "")
    {
        var head = new Grid { ColumnSpacing = 8 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(new TextBlock { Text = title, Style = Shared("BodyStrongTextBlockStyle"), TextTrimming = TextTrimming.CharacterEllipsis });
        var time = new TextBlock { Text = when, Style = Shared("MetaTextStyle") };
        Grid.SetColumn(time, 1);
        head.Children.Add(time);
        var body = new StackPanel { Spacing = 2, Children = { head } };
        if (excerpt is not null) body.Children.Add(excerpt);
        var button = new Button
        {
            Content = body,
            Style = Shared("IconButtonStyle"),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(8),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, "search-result");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, string.Join(", ", new[] { title, excerpt?.Text, when }.Where(part => !string.IsNullOrEmpty(part))));
        button.Click += (_, _) => chosen();
        return button;
    }

    /// <summary>
    /// The part of a message around its first match, on one line, with the matching words highlighted. The core's
    /// ranges count UTF-16 units, as .NET strings do, so they apply as they come.
    /// </summary>
    private static TextBlock Excerpt(string text, TextRange[] ranges)
    {
        var first = ranges.Length == 0 ? 0 : (int)ranges.Min(range => range.Start);
        var from = first > ExcerptLead ? first - ExcerptLead : 0;
        var prefix = from > 0 ? "…" : "";
        var line = prefix + text[from..].Replace('\n', ' ').Replace('\r', ' ');
        var block = new TextBlock { Text = line, Style = Shared("SecondaryTextStyle"), MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.Wrap };
        var highlighter = new TextHighlighter();
        foreach (var range in ranges.Where(range => range.Start >= from && range.End <= text.Length))
        {
            var start = (int)range.Start - from + prefix.Length;
            highlighter.Ranges.Add(new Microsoft.UI.Xaml.Documents.TextRange { StartIndex = start, Length = (int)(range.End - range.Start) });
        }
        if (highlighter.Ranges.Count > 0) block.TextHighlighters.Add(highlighter);
        return block;
    }

    private static Style Shared(string key) => (Style)Application.Current.Resources[key];
}
