using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Buccanet.Windows.Features.Composer;

/// <summary>
/// Typing <c>@</c> in a group opens the members above the field; Up and Down move, Enter or Tab insert the name, and
/// admins are also offered everyone.
/// </summary>
public sealed partial class ComposerView
{
    private List<MentionName> _candidates = new();
    private MentionQuery? _query;

    private void UpdateMentions()
    {
        if (_room is not { } room || !RoomListPreview.IsGroup(room))
        {
            HideMentions();
            return;
        }
        _query = ComposerRules.ActiveMention(Input.Text, Input.SelectionStart);
        if (_query is not { } query)
        {
            HideMentions();
            return;
        }
        var members = room.Members.Where(member => !member.Own).Select(member => new MentionName(member.DeviceId, member.Name)).DistinctBy(m => m.Name);
        _candidates = ComposerRules.Candidates(members, query.Query);
        if (room.Admin)
        {
            foreach (var everyone in new[] { "all", "everyone" })
            {
                if (everyone.StartsWith(query.Query, StringComparison.OrdinalIgnoreCase)) _candidates.Add(new MentionName(MessageMarkup.Everyone, everyone));
            }
        }
        if (_candidates.Count == 0)
        {
            HideMentions();
            return;
        }
        MentionList.ItemsSource = _candidates.Select(Label).ToList();
        MentionList.SelectedIndex = 0;
        MentionPanel.Visibility = Visibility.Visible;
    }

    private static string Label(MentionName candidate) =>
        candidate.DeviceId == MessageMarkup.Everyone ? Strings.Format("MentionEveryone", candidate.Name) : candidate.Name;

    private void HideMentions()
    {
        MentionPanel.Visibility = Visibility.Collapsed;
        _query = null;
    }

    /// <summary>Keys the field gives the member list while it is open; true when one was used.</summary>
    private bool MentionKey(KeyRoutedEventArgs e)
    {
        if (MentionPanel.Visibility != Visibility.Visible || _candidates.Count == 0) return false;
        switch (e.Key)
        {
            case global::Windows.System.VirtualKey.Down:
                MentionList.SelectedIndex = (MentionList.SelectedIndex + 1) % _candidates.Count;
                break;
            case global::Windows.System.VirtualKey.Up:
                MentionList.SelectedIndex = (MentionList.SelectedIndex + _candidates.Count - 1) % _candidates.Count;
                break;
            case global::Windows.System.VirtualKey.Enter or global::Windows.System.VirtualKey.Tab:
                Insert(_candidates[Math.Max(0, MentionList.SelectedIndex)]);
                break;
            default:
                return false;
        }
        e.Handled = true;
        return true;
    }

    private void OnMentionClick(object sender, ItemClickEventArgs e)
    {
        var index = MentionList.Items.IndexOf(e.ClickedItem);
        if (index >= 0 && index < _candidates.Count) Insert(_candidates[index]);
    }

    private void Insert(MentionName candidate)
    {
        if (_query is not { } query) return;
        var (text, caret) = ComposerRules.InsertMention(Input.Text, query, candidate.Name);
        Input.Text = text;
        Input.Select(caret, 0);
        HideMentions();
        Input.Focus(FocusState.Programmatic);
    }
}
