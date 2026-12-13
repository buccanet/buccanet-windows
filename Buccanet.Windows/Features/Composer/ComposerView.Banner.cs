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
        var author = message.Own ? Strings.Get("You") : message.AuthorName;
        var quote = new Quote(message.Id, author, RoomListPreview.OneLine(message.Text), true, false);
        _drafts[room.RoomId] = Draft with { ReplyTo = quote, Editing = null };
        FlushDraft(room.RoomId);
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
        var shown = draft.Editing is not null || draft.ReplyTo is not null;
        Banner.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (!shown) return;
        if (draft.Editing is { } edited)
        {
            BannerGlyph.Glyph = Glyphs.Edit;
            BannerTitle.Text = Strings.Get("EditingBanner");
            BannerText.Text = RoomListPreview.OneLine(edited.Text);
        }
        else if (draft.ReplyTo is { } quote)
        {
            BannerGlyph.Glyph = Glyphs.Reply;
            BannerTitle.Text = Strings.Format("ReplyingTo", quote.AuthorName);
            BannerText.Text = Answered(quote);
        }
        ShowSendButton();
    }

    /// <summary>The line the reply bar shows for the message answered, or why it can no longer be answered.</summary>
    private static string Answered(Quote quote) =>
        quote.Deleted ? Strings.Get("MessageDeleted") : quote.Available ? RoomListPreview.OneLine(quote.Excerpt) : Strings.Get("MessageUnavailable");

    private void OnCancelBanner(object sender, RoutedEventArgs e) => CancelBanner();

    private void CancelBanner()
    {
        if (_room is not { } room) return;
        var editing = Draft.Editing is not null;
        _drafts[room.RoomId] = editing ? DraftState.Empty : Draft with { ReplyTo = null };
        if (editing)
        {
            Open(room);
        }
        else
        {
            FlushDraft(room.RoomId);
            ShowBanner(Draft);
        }
        Input.Focus(FocusState.Programmatic);
    }
}
