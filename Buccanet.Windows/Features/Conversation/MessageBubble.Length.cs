using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// A long message shows its first 30 lines, cut with an ellipsis, and Read more under them opens it whole in place;
/// it stays open while the room does. Lines break inside a word too long for the bubble.
/// </summary>
public sealed partial class MessageBubble
{
    private const int CollapsedLines = 30;

    /// <summary>Lays the text out whole, or cut at 30 lines when the person has not opened it.</summary>
    private void ShowLength(string messageId)
    {
        var whole = _host?.IsExpanded(messageId) == true;
        Body.MaxLines = whole ? 0 : CollapsedLines;
        Body.TextTrimming = whole ? TextTrimming.None : TextTrimming.CharacterEllipsis;
        ShowReadMore();
    }

    private void OnBodyTrimmed(RichTextBlock sender, IsTextTrimmedChangedEventArgs args) => ShowReadMore();

    /// <summary>Read more stands under the cut text, on the line of the time, which the text leaves free for it.</summary>
    private void ShowReadMore()
    {
        var cut = Body.IsTextTrimmed && Body.MaxLines > 0;
        ReadMore.Visibility = cut ? Visibility.Visible : Visibility.Collapsed;
        if (!cut)
        {
            Body.Margin = new Thickness(0);
            return;
        }
        ReadMore.Measure(new global::Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        Body.Margin = new Thickness(0, 0, 0, ReadMore.DesiredSize.Height);
    }

    private void OnReadMore(object sender, RoutedEventArgs e)
    {
        if (_message is null) return;
        Core.TraceLog.Write($"bubble: read more on {_message.Id}");
        _host?.Expand(_message.Id);
        ShowLength(_message.Id);
    }
}
