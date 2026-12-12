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

    private async void OnNavigation(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.IsSettingsInvoked)
        {
            await SettingsDialog.ShowAsync(_context, Root.XamlRoot);
            Navigation.SelectedItem = ChatsItem;
            return;
        }
        if (args.InvokedItemContainer == StarredItem)
        {
            await RoomList.ShowStarredAsync();
            return;
        }
        RoomList.ShowArchive(args.InvokedItemContainer == ArchivedItem);
        if (_narrow) Conversation.Close();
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
