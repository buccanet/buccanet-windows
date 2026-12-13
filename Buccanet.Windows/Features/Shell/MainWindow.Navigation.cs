using Buccanet.Windows.Features.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Shell;

/// <summary>
/// The main destinations in the navigation pane (rooms, archive, starred, settings), and the layout by width: the
/// list and the conversation side by side on wide windows, one at a time with a way back on narrow ones.
/// </summary>
public sealed partial class MainWindow
{
    private const double NarrowWidth = 760;
    private bool _narrow;
    private NavigationViewItem? _destination;

    /// <summary>Rooms and Archived are destinations: choosing one by mouse, keyboard or UI Automation shows it.</summary>
    private async void OnNavigationSelected(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            Navigation.SelectedItem = _destination;
            await SettingsDialog.ShowAsync(_context, Root.XamlRoot);
            return;
        }
        if (args.SelectedItem is not NavigationViewItem chosen || (chosen != ChatsItem && chosen != ArchivedItem) || chosen == _destination) return;
        _destination = chosen;
        RoomList.ShowArchive(chosen == ArchivedItem);
        if (_narrow) Conversation.Close();
    }

    /// <summary>Starred opens the starred messages without leaving the destination.</summary>
    private async void OnNavigationInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer == StarredItem) await RoomList.ShowStarredAsync();
    }

    private void OnChatSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _narrow = e.NewSize.Width < NarrowWidth;
        Arrange();
    }

    /// <summary>Wide: both panes. Narrow: the open room alone with a back button, else the list alone.</summary>
    private void Arrange()
    {
        var open = Conversation.Room is not null;
        ListColumn.Width = _narrow && open ? new GridLength(0) : new GridLength(_narrow ? 1 : 340, _narrow ? GridUnitType.Star : GridUnitType.Pixel);
        ConversationColumn.Width = _narrow && !open ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        ListColumn.MinWidth = _narrow && open ? 0 : 280;
        RoomList.Visibility = _narrow && open ? Visibility.Collapsed : Visibility.Visible;
        Conversation.Visibility = _narrow && !open ? Visibility.Collapsed : Visibility.Visible;
        Conversation.ShowBack(_narrow && open);
    }
}
