using Buccanet.Sdk;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// Searching inside the room: the results step from the newest back with previous and next and a "3 of 12" count,
/// and a date opens the room at the first message of that day.
/// </summary>
public sealed partial class ConversationView
{
    private SearchHit[] _hits = [];
    private int _hitIndex = -1;
    private DispatcherQueueTimer? _roomSearchPace;

    public bool OpenRoomSearch()
    {
        if (Room is null) return false;
        RoomSearchBar.Visibility = Visibility.Visible;
        RoomSearchBox.Focus(FocusState.Keyboard);
        RoomSearchBox.SelectAll();
        return true;
    }

    private void OnRoomSearchButton(object sender, RoutedEventArgs e) => OpenRoomSearch();

    /// <summary>Ctrl and F search the open room, unless an input method is composing in the field.</summary>
    private void OnRoomSearchShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) => args.Handled = !Composing && OpenRoomSearch();

    /// <summary>An input method is composing in the composer, so shortcuts leave the keys to it.</summary>
    public bool Composing => Composer.IsComposing;

    private void CloseRoomSearch()
    {
        RoomSearchBar.Visibility = Visibility.Collapsed;
        RoomSearchBox.Text = "";
        _hits = [];
        _hitIndex = -1;
        RoomSearchCount.Text = "";
    }

    private void OnCloseRoomSearch(object sender, RoutedEventArgs e) => CloseRoomSearch();

    private void OnRoomSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (_roomSearchPace is null)
        {
            _roomSearchPace = DispatcherQueue.CreateTimer();
            _roomSearchPace.Interval = TimeSpan.FromMilliseconds(250);
            _roomSearchPace.IsRepeating = false;
            _roomSearchPace.Tick += async (_, _) => await SearchRoomAsync();
        }
        _roomSearchPace.Stop();
        _roomSearchPace.Start();
    }

    private async Task SearchRoomAsync()
    {
        var query = RoomSearchBox.Text.Trim();
        if (Room is not { } room || query.Length == 0)
        {
            _hits = [];
            _hitIndex = -1;
            ShowHitCount();
            return;
        }
        var hits = await Session.Client.SearchRoom(room.RoomId, query);
        if (RoomSearchBox.Text.Trim() != query) return;
        _hits = hits;
        _hitIndex = hits.Length - 1;
        ShowHitCount();
        await GoToHitAsync();
    }

    private void OnRoomSearchKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != global::Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        var shift = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(global::Windows.System.VirtualKey.Shift)
            .HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);
        Step(shift ? 1 : -1);
    }

    private void OnRoomSearchPrevious(object sender, RoutedEventArgs e) => Step(-1);

    private void OnRoomSearchNext(object sender, RoutedEventArgs e) => Step(1);

    /// <summary>Moves to an older (-1) or newer (+1) result; results are oldest first.</summary>
    private async void Step(int direction)
    {
        if (_hits.Length == 0) return;
        _hitIndex = Math.Clamp(_hitIndex + direction, 0, _hits.Length - 1);
        ShowHitCount();
        await GoToHitAsync();
    }

    private async Task GoToHitAsync()
    {
        if (_hitIndex < 0 || _hitIndex >= _hits.Length) return;
        await RevealAsync(_hits[_hitIndex].Message.Id);
    }

    private void ShowHitCount()
    {
        var query = RoomSearchBox.Text.Trim();
        RoomSearchCount.Text = query.Length == 0 ? "" : _hits.Length == 0
            ? Strings.Get("SearchNoMatch")
            : Strings.Format("SearchPosition", _hits.Length - _hitIndex, _hits.Length);
        RoomSearchPrevious.IsEnabled = _hitIndex > 0;
        RoomSearchNext.IsEnabled = _hitIndex >= 0 && _hitIndex < _hits.Length - 1;
    }

    private async void OnDateJump(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (Room is not { } room || args.NewDate is not { } date) return;
        var start = TimeLabels.ToUnixMs(date.Date);
        try
        {
            if (await Session.Client.MessageNear(room.RoomId, start) is { } messageId) await RevealAsync(messageId);
        }
        catch (Exception error)
        {
            Context.ShowNotice(Strings.Failure(error));
        }
    }
}
