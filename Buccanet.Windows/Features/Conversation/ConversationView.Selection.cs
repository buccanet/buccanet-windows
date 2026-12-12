using Buccanet.Sdk;
using Buccanet.Windows.Features.Actions;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// Several messages at once: the header counts them and offers Copy, Forward, Star and Delete, each acting only on
/// the messages that allow it; and the undo bar that follows a deletion for the person.
/// </summary>
public sealed partial class ConversationView
{
    private static readonly TimeSpan UndoTime = TimeSpan.FromSeconds(5);
    private readonly Dictionary<string, ChatMessage> _selected = new();
    private bool _selecting;
    private List<ChatMessage> _undoable = new();
    private DispatcherQueueTimer? _undoTimer;

    public bool Selecting => _selecting;

    public bool IsSelected(string messageId) => _selected.ContainsKey(messageId);

    private void StartSelection(ChatMessage first)
    {
        _selecting = true;
        _selected.Clear();
        _selected[first.Id] = first;
        ShowSelection();
    }

    public void ToggleSelected(ChatMessage message)
    {
        if (!_selected.Remove(message.Id)) _selected[message.Id] = message;
        if (_selected.Count == 0) EndSelection();
        else ShowSelection();
    }

    private void EndSelection()
    {
        if (!_selecting) return;
        _selecting = false;
        _selected.Clear();
        ShowSelection();
    }

    private void ShowSelection()
    {
        SelectionBar.Visibility = _selecting ? Visibility.Visible : Visibility.Collapsed;
        Header.Visibility = _selecting || Room is null ? Visibility.Collapsed : Visibility.Visible;
        SelectionCount.Text = Strings.Format(_selected.Count == 1 ? "SelectedOne" : "SelectedMany", _selected.Count);
        RefreshRows();
    }

    /// <summary>Shows every realized row again from the timeline, after a change of mode such as selection.</summary>
    private void RefreshRows()
    {
        if (_timeline is null) return;
        foreach (var child in Realized())
        {
            if (child is not MessageBubble bubble) continue;
            var index = Timeline.GetElementIndex(bubble);
            if (index >= 0 && index < _timeline.Rows.Count && _timeline.Rows[index] is MessageRow row) bubble.Show(row, this);
        }
    }

    private void OnCancelSelection(object sender, RoutedEventArgs e) => EndSelection();

    private void OnSelectionCopy(object sender, RoutedEventArgs e)
    {
        var copied = RoomRules.CopiedText(_selected.Values.Where(m => !m.Deleted && m.Text.Length > 0), Strings.Culture, Strings.Get("You"));
        var package = new DataPackage();
        package.SetText(copied);
        Clipboard.SetContent(package);
        EndSelection();
    }

    private async void OnSelectionForward(object sender, RoutedEventArgs e)
    {
        var messages = await Forwardable(_selected.Values.Where(m => !m.Deleted).OrderBy(m => m.Seq));
        if (messages.Count < _selected.Count) Context.ShowNotice(Strings.Get("ForwardNeedsDownload"));
        if (messages.Count == 0) return;
        var rooms = await ForwardDialog.ChooseAsync(Session, XamlRoot, messages.Count);
        if (rooms.Length == 0) return;
        EndSelection();
        Context.Try(async () =>
        {
            foreach (var message in messages) await Session.Client.ForwardMessage(message.RoomId, message.Id, rooms);
        });
    }

    private void OnSelectionStar(object sender, RoutedEventArgs e)
    {
        var messages = _selected.Values.Where(m => !m.Deleted).ToList();
        var star = messages.Any(m => !m.Starred);
        EndSelection();
        Context.Try(async () =>
        {
            foreach (var message in messages) _timeline!.Replace(await Session.Client.SetStarred(message.RoomId, message.Id, star));
        });
    }

    private async void OnSelectionDelete(object sender, RoutedEventArgs e)
    {
        var messages = _selected.Values.ToList();
        var everyone = await AllowDeleteForEveryone(messages);
        var choice = await DeleteDialog.ChooseAsync(XamlRoot, everyone, messages.Count);
        if (choice == DeleteChoice.None) return;
        EndSelection();
        if (choice == DeleteChoice.ForMe) DeleteForMe(messages);
        else Context.Try(async () =>
        {
            foreach (var message in messages) await Session.Client.DeleteForEveryone(message.RoomId, message.Id);
        });
    }

    /// <summary>The messages that can go now: forwarding waits until this device holds their attachments.</summary>
    private async Task<List<ChatMessage>> Forwardable(IEnumerable<ChatMessage> messages)
    {
        var ready = new List<ChatMessage>();
        foreach (var message in messages)
        {
            var allowed = await Session.Client.MessageActions(message.RoomId, message.Id);
            if (allowed.Forward && !allowed.ForwardNeedsDownload) ready.Add(message);
        }
        return ready;
    }

    private async Task<bool> AllowDeleteForEveryone(List<ChatMessage> messages)
    {
        foreach (var message in messages)
        {
            if (!(await Session.Client.MessageActions(message.RoomId, message.Id)).DeleteForEveryone) return false;
        }
        return true;
    }

    /// <summary>Hides the messages on every device of the person, with five seconds to undo.</summary>
    private void DeleteForMe(List<ChatMessage> messages)
    {
        foreach (var message in messages) _timeline?.Drop(message.Id);
        _undoable = messages;
        UndoBar.Message = Strings.Format(messages.Count == 1 ? "DeletedForMeOne" : "DeletedForMeMany", messages.Count);
        UndoBar.IsOpen = true;
        _undoTimer ??= CreateUndoTimer();
        _undoTimer.Stop();
        _undoTimer.Start();
        Context.Try(async () =>
        {
            foreach (var message in messages) await Session.Client.DeleteForMe(message.RoomId, message.Id);
        });
    }

    private DispatcherQueueTimer CreateUndoTimer()
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = UndoTime;
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            UndoBar.IsOpen = false;
            _undoable = new();
        };
        return timer;
    }

    private void OnUndo(object sender, RoutedEventArgs e)
    {
        var messages = _undoable;
        _undoable = new();
        UndoBar.IsOpen = false;
        _undoTimer?.Stop();
        Context.Try(async () =>
        {
            foreach (var message in messages)
            {
                await Session.Client.UndoDeleteForMe(message.RoomId, message.Id);
                await _timeline!.RestoreAsync(message.Id);
            }
        });
    }
}
