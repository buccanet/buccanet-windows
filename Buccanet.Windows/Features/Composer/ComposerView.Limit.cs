using Buccanet.Sdk;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;

namespace Buccanet.Windows.Features.Composer;

/// <summary>
/// The length of a message: typing stops at the core's limit, a paste that would pass it is cut there with a notice,
/// and over the last 500 characters a quiet count stands beside the send button.
/// </summary>
public sealed partial class ComposerView
{
    private static readonly int MaxChars = (int)BuccanetFfiMethods.TextMaxChars();

    /// <summary>
    /// Cuts a text set from elsewhere at the limit, and lets typing reach it and no further. The field counts UTF-16
    /// units, the core characters: the field's own limit follows the characters left.
    /// </summary>
    /// <returns>True when the text was cut, which changes it again.</returns>
    private bool KeepWithinLimit()
    {
        var count = TextLimit.Count(Input.Text);
        if (count > MaxChars)
        {
            var caret = Input.SelectionStart;
            Input.Text = TextLimit.Fit(Input.Text, MaxChars);
            Input.SelectionStart = Math.Min(caret, Input.Text.Length);
            return true;
        }
        Input.MaxLength = Input.Text.Length + (MaxChars - count);
        var shown = TextLimit.ShowsCount(count, MaxChars);
        CharCount.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (shown) CharCount.Text = Strings.Format("ComposerCount", count.ToString("N0", Strings.Culture), MaxChars.ToString("N0", Strings.Culture));
        return false;
    }

    /// <summary>Pastes text where the caret is, as much of it as the limit leaves room for.</summary>
    private async Task PasteTextAsync(DataPackageView data)
    {
        var pasted = (await data.GetTextAsync()).Replace("\r\n", "\r");
        var fitted = TextLimit.Fit(pasted, TextLimit.Room(Input.Text, Input.SelectedText, MaxChars));
        var at = Input.SelectionStart;
        Input.SelectedText = fitted;
        Input.Select(at + fitted.Length, 0);
        if (fitted.Length < pasted.Length) _context!.ShowNotice(Strings.Format("NoticeTextCut", MaxChars.ToString("N0", Strings.Culture)));
    }
}
