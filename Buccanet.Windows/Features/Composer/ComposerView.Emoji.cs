using Buccanet.Windows.Features.Actions;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace Buccanet.Windows.Features.Composer;

/// <summary>
/// Emoji in the field: the picker opens beside the composer with the recent emoji first and inserts at the caret,
/// keeping the text and the focus; Backspace removes a flag, a family or a skin tone as one character.
/// </summary>
public sealed partial class ComposerView
{
    private void OnEmoji(object sender, RoutedEventArgs e) => EmojiPicker.Show(EmojiButton, Insert);

    private void Insert(string emoji)
    {
        var start = Input.SelectionStart;
        Input.SelectedText = emoji;
        Input.Select(start + emoji.Length, 0);
        Input.Focus(FocusState.Programmatic);
    }

    /// <summary>Backspace with no selection removes the whole grapheme before the caret; true when it did.</summary>
    private bool BackspaceGrapheme(KeyRoutedEventArgs e)
    {
        if (e.Key != global::Windows.System.VirtualKey.Back || Input.SelectionLength > 0 || _composing) return false;
        var caret = Input.SelectionStart;
        var start = Graphemes.PreviousBoundary(Input.Text, caret);
        if (caret - start <= 1) return false;
        Input.Select(start, caret - start);
        Input.SelectedText = "";
        e.Handled = true;
        return true;
    }
}
