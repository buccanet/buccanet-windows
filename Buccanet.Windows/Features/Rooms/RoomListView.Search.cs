using Buccanet.Sdk;
using Buccanet.Windows.Features.Search;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>One field above the list searches rooms, contacts and messages as the person types.</summary>
public sealed partial class RoomListView
{
    private readonly DispatcherQueueTimer _searchPace;
    private SearchResultsView? _results;

    private void OnSearchChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        _searchPace.Stop();
        if (sender.Text.Trim().Length == 0)
        {
            CloseSearch();
            return;
        }
        _searchPace.Start();
    }

    private async Task SearchAsync()
    {
        var query = SearchBox.Text.Trim();
        if (query.Length == 0 || _context is null) return;
        var kind = _results?.Kind;
        var found = kind is { } only
            ? new SearchResults([], [], await Session.Client.SearchKind(query, only))
            : await Session.Client.Search(query);
        if (SearchBox.Text.Trim() != query) return;
        if (_results is null)
        {
            _results = new SearchResultsView();
            _results.KindChanged += async () => await SearchAsync();
            _results.RoomChosen += (roomId, messageId) =>
            {
                Select(roomId);
                Choose(roomId, messageId);
            };
            _results.ContactChosen += personId => _context.Try(async () =>
            {
                var room = await Session.Client.OpenDirect(personId);
                await Session.RefreshRoomsAsync();
                Select(room.RoomId);
                Choose(room.RoomId, null);
            });
        }
        _results.Show(found, Session);
        ResultsHost.Content = _results;
        ShowResults(true);
    }

    private void CloseSearch() => ShowResults(false);

    private void ShowResults(bool shown)
    {
        ResultsHost.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        var list = shown ? Visibility.Collapsed : Visibility.Visible;
        Rooms.Visibility = list;
        FilterScroller.Visibility = shown || _archive ? Visibility.Collapsed : Visibility.Visible;
        if (shown)
        {
            ArchivedEntry.Visibility = Visibility.Collapsed;
            EmptyText.Visibility = Visibility.Collapsed;
            return;
        }
        Sync();
    }
}
