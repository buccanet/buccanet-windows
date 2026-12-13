using Buccanet.Windows.Core;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Contacts;

/// <summary>
/// The people who can be invited, contacts first, with a search field and one or several choices. It shows at once
/// and fills in as the contacts arrive.
/// </summary>
public sealed class PeoplePicker
{
    private readonly TextBox _search = new() { PlaceholderText = Strings.Get("PeopleSearch") };
    private readonly ListView _list;
    private readonly HashSet<string> _chosen = new();
    private readonly StackPanel _chips = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private List<Person> _people = [];

    public PeoplePicker(bool several)
    {
        _list = new ListView { SelectionMode = several ? ListViewSelectionMode.Multiple : ListViewSelectionMode.Single, MaxHeight = 360 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_search, Strings.Get("PeopleSearch"));
        _search.TextChanged += (_, _) => Fill();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_list, "people");
        _list.SelectionChanged += OnSelection;
        var chips = new ScrollViewer { Content = _chips, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollMode = ScrollMode.Disabled };
        View = new StackPanel { Spacing = 8, Width = 380, Children = { chips, _search, _list } };
    }

    public UIElement View { get; }

    public IReadOnlyCollection<string> Chosen => _chosen;

    public event Action? ChoiceChanged;

    /// <summary>Reads who can be invited from the contacts and the rooms the device holds.</summary>
    public void Load(Session session)
    {
        _people = People.Invitable(session.Contacts, session.Rooms.All);
        Fill();
        if (_people.Count == 0) ((StackPanel)View).Children.Add(new TextBlock { Text = Strings.Get("PeopleNone"), TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["SecondaryTextStyle"] });
    }

    private void Fill()
    {
        _list.SelectionChanged -= OnSelection;
        _list.Items.Clear();
        foreach (var person in _people.Where(person => People.Matches(person, _search.Text)))
        {
            var label = person.Contact ? person.Name : Strings.Format("PeopleMet", person.Name);
            var item = new ListViewItem { Content = label, Tag = person.PersonId };
            _list.Items.Add(item);
            if (_chosen.Contains(person.PersonId)) _list.SelectedItems.Add(item);
        }
        _list.SelectionChanged += OnSelection;
    }

    private void OnSelection(object sender, SelectionChangedEventArgs e)
    {
        if (_list.SelectionMode == ListViewSelectionMode.Single) _chosen.Clear();
        foreach (var added in e.AddedItems.OfType<ListViewItem>()) _chosen.Add((string)added.Tag);
        foreach (var removed in e.RemovedItems.OfType<ListViewItem>()) _chosen.Remove((string)removed.Tag);
        ShowChips();
        ChoiceChanged?.Invoke();
    }

    /// <summary>The people chosen so far, each a chip that takes them out again.</summary>
    private void ShowChips()
    {
        _chips.Children.Clear();
        if (_list.SelectionMode != ListViewSelectionMode.Multiple) return;
        foreach (var person in _people.Where(person => _chosen.Contains(person.PersonId)))
        {
            var chip = new Button { Style = (Style)Application.Current.Resources["ChipButtonStyle"] };
            chip.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children = { new TextBlock { Text = person.Name }, new FontIcon { Glyph = Design.Glyphs.Close, FontSize = 10 } },
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(chip, "person-chip");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(chip, Strings.Format("PeopleRemove", person.Name));
            chip.Click += (_, _) =>
            {
                _chosen.Remove(person.PersonId);
                Fill();
                ShowChips();
                ChoiceChanged?.Invoke();
            };
            _chips.Children.Add(chip);
        }
    }
}
