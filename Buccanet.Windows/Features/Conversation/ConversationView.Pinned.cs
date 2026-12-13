using Buccanet.Sdk;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>The pinned bar under the header: it shows one pin at a time, jumps to it and moves on to the next.</summary>
public sealed partial class ConversationView
{
    private int _pinIndex;

    private void ShowPinned(RoomInfo room)
    {
        var pins = room.Pinned;
        PinnedBar.Visibility = pins.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (pins.Length == 0) return;
        _pinIndex = Math.Clamp(_pinIndex, 0, pins.Length - 1);
        var pin = pins[_pinIndex];
        PinnedAuthor.Text = Quotes.Author(pin, Strings.Get("You"));
        PinnedText.Text = pin.Deleted ? Strings.Get("MessageDeleted") : RoomListPreview.OneLine(pin.Excerpt);
        PinnedCount.Text = pins.Length > 1 ? Strings.Format("PinnedCount", _pinIndex + 1, pins.Length) : "";
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(PinnedBar, Strings.Format("PinnedBarName", PinnedAuthor.Text, PinnedText.Text));
    }

    private async void OnPinnedBar(object sender, RoutedEventArgs e)
    {
        if (Room is not { } room || room.Pinned.Length == 0) return;
        var pin = room.Pinned[Math.Clamp(_pinIndex, 0, room.Pinned.Length - 1)];
        if (pin.Available && !pin.Deleted) await RevealAsync(pin.Id);
        _pinIndex = (_pinIndex + 1) % room.Pinned.Length;
        ShowPinned(room);
    }
}
