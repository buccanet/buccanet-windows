using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Composer;

/// <summary>The card above the field while replying to a message or editing one, removable with its button or Escape.</summary>
public sealed partial class ComposerView
{
    public void StartReply(ChatMessage message)
    {
        if (_room is not { } room || message.RoomId != room.RoomId) return;
        Remember(room.RoomId);
        _drafts[room.RoomId] = Draft with { ReplyTo = message, Editing = null };
        ShowBanner(Draft);
        Input.Focus(FocusState.Programmatic);
    }

    public void StartEdit(ChatMessage message)
    {
        if (_room is not { } room || message.RoomId != room.RoomId) return;
        _drafts[room.RoomId] = DraftState.Empty with { Text = message.Text, SelectionStart = message.Text.Length, Editing = message };
        Open(room);
    }

    /// <summary>The relay refused an edit: its text goes back in the field, with the reason.</summary>
    public void EditRefused(ChatMessage message, string text)
    {
        if (_room?.RoomId != message.RoomId) return;
        _drafts[message.RoomId] = DraftState.Empty with { Text = text, SelectionStart = text.Length, Editing = message };
        Open(_room);
    }

    private void ShowBanner(DraftState draft)
    {
        var quoted = draft.Editing ?? draft.ReplyTo;
        Banner.Visibility = quoted is null ? Visibility.Collapsed : Visibility.Visible;
        if (quoted is null) return;
        var editing = draft.Editing is not null;
        BannerGlyph.Glyph = editing ? Glyphs.Edit : Glyphs.Reply;
        BannerTitle.Text = editing ? Strings.Get("EditingBanner") : Strings.Format("ReplyingTo", quoted.Own ? Strings.Get("You") : quoted.AuthorName);
        BannerText.Text = RoomListPreview.OneLine(quoted.Text);
        ShowSendButton();
    }

    private void OnCancelBanner(object sender, RoutedEventArgs e) => CancelBanner();

    private void CancelBanner()
    {
        if (_room is not { } room) return;
        var editing = Draft.Editing is not null;
        _drafts[room.RoomId] = editing ? DraftState.Empty : Draft with { ReplyTo = null };
        if (editing) Open(room);
        else ShowBanner(Draft);
        Input.Focus(FocusState.Programmatic);
    }
}
