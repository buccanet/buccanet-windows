using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Features.Actions;
using Buccanet.Windows.Features.Composer;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.ApplicationModel.DataTransfer;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// What the person does to a message. Each change shows at once from the core's answer, and a refusal from the
/// relay reverts it with a word of why.
/// </summary>
public sealed partial class ConversationView : IMessageCommands, IComposerHost
{
    private const double DimmedOpacity = 0.55;

    public async void OpenMenu(MessageBubble bubble, ChatMessage message, global::Windows.Foundation.Point? at)
    {
        if (Room is not { } room || _selecting) return;
        MessageActions allowed;
        try
        {
            allowed = await Session.Client.MessageActions(room.RoomId, message.Id);
        }
        catch (Exception error)
        {
            Context.ShowNotice(Strings.Failure(error));
            return;
        }
        var menu = MessageMenu.Build(message, allowed, this, bubble);
        var opening = System.Diagnostics.Stopwatch.StartNew();
        menu.Opening += (_, _) => opening.Restart();
        menu.Opened += (_, _) =>
        {
            TraceLog.Write($"menu: opened {opening.ElapsedMilliseconds} ms after opening");
            Dim(bubble, true);
        };
        menu.Closed += (_, _) => Dim(bubble, false);
        var options = new FlyoutShowOptions { ShowMode = FlyoutShowMode.Standard };
        if (at is { } point) options.Position = point;
        menu.ShowAt(bubble, options);
    }

    /// <summary>The bubble whose menu is open stays in place while the rest of the timeline dims slightly.</summary>
    private void Dim(MessageBubble chosen, bool dim)
    {
        var others = Realized().Where(child => child != chosen).ToList();
        foreach (var child in others) child.Opacity = dim ? DimmedOpacity : 1;
        TraceLog.Write(FormattableString.Invariant($"menu: {others.Count} other rows at {(dim ? DimmedOpacity : 1)}, {chosen.MessageId} at {chosen.Opacity}"));
    }

    public void QuickReact(ChatMessage message) => React(message, Rules.RoomRules.QuickReactions[0]);

    /// <summary>Reacts with an emoji; the person's current emoji takes the reaction back.</summary>
    public void React(ChatMessage message, string emoji)
    {
        var mine = message.Reactions.FirstOrDefault(r => r.Mine)?.Emoji;
        var chosen = mine == emoji ? "" : emoji;
        Context.Try(async () => _timeline!.Replace(await Session.Client.React(message.RoomId, message.Id, chosen)));
    }

    public void MoreReactions(ChatMessage message, FrameworkElement anchor) => EmojiPicker.Show(anchor, emoji => React(message, emoji));

    public void OpenReactions(ChatMessage message) => _ = ReactionsDialog.ShowAsync(Context, XamlRoot, message);

    public void ReplyTo(ChatMessage message) => Composer.StartReply(message);

    public void Reply(ChatMessage message) => Composer.StartReply(message);

    /// <summary>
    /// Answers a message in the direct chat with its author: the core puts the quote, with its room, in that chat's
    /// draft, and the chat opens with the reply bar.
    /// </summary>
    public void ReplyPrivately(ChatMessage message) => Context.Try(async () =>
    {
        var direct = await Session.Client.OpenPrivateReply(message.RoomId, message.Id);
        Composer.ForgetKept(direct.RoomId);
        await Session.RefreshRoomsAsync();
        OpenElsewhere(direct.RoomId);
    });

    public void OpenAt(string roomId, string messageId) => OpenElsewhere(roomId, messageId);

    public void Copy(ChatMessage message)
    {
        var package = new DataPackage();
        package.SetText(message.Text);
        Clipboard.SetContent(package);
    }

    /// <summary>Forwards a message, once this device holds its attachments; otherwise says to open them first.</summary>
    public async void Forward(ChatMessage message, MessageActions allowed)
    {
        if (allowed.ForwardNeedsDownload)
        {
            Context.ShowNotice(Strings.Get("ForwardNeedsDownload"));
            return;
        }
        var rooms = await ForwardDialog.ChooseAsync(Session, XamlRoot, 1);
        if (rooms.Length == 0) return;
        Context.Try(async () =>
        {
            await Session.Client.ForwardMessage(message.RoomId, message.Id, rooms);
            Context.ShowNotice(Strings.Plural("Forwarded", rooms.Length, rooms.Length));
        });
    }

    public void Star(ChatMessage message) =>
        Context.Try(async () => _timeline!.Replace(await Session.Client.SetStarred(message.RoomId, message.Id, !message.Starred)));

    public async void Pin(ChatMessage message)
    {
        if (message.Pinned)
        {
            Context.Try(async () => _timeline!.Replace(await Session.Client.PinMessage(message.RoomId, message.Id, 0)));
            return;
        }
        if (await PinDialog.ChooseAsync(XamlRoot) is not { } length) return;
        Context.Try(async () => _timeline!.Replace(await Session.Client.PinMessage(message.RoomId, message.Id, (ulong)length.TotalMilliseconds)));
    }

    public void Edit(ChatMessage message) => Composer.StartEdit(message);

    public void Info(ChatMessage message) => _ = MessageInfoDialog.ShowAsync(Context, XamlRoot, message);

    public void Select(ChatMessage message) => StartSelection(message);

    public async void Delete(ChatMessage message, MessageActions allowed)
    {
        var choice = await DeleteDialog.ChooseAsync(XamlRoot, allowed.DeleteForEveryone, 1);
        if (choice == DeleteChoice.ForMe) DeleteForMe([message]);
        if (choice == DeleteChoice.ForEveryone) Context.Try(() => Session.Client.DeleteForEveryone(message.RoomId, message.Id));
    }

    public void Retry(ChatMessage message) =>
        Context.Try(async () => _timeline!.Replace(await Session.Client.RetryMessage(message.RoomId, message.Id)));

    public void Discard(ChatMessage message) => Context.Try(async () =>
    {
        await Session.Client.DiscardMessage(message.RoomId, message.Id);
        _timeline!.Drop(message.Id);
    });

    public void Queued(ChatMessage message) => _timeline?.ShowOwn(message);

    public void Updated(ChatMessage message) => _timeline?.Replace(message);

    public void OpenRoom(string roomId) => OpenElsewhere(roomId);

    /// <summary>The relay refused a change: an edit's text goes back to the composer, and the person reads why.</summary>
    private void Refused(ClientEvent.ChangeRefused refused)
    {
        if (refused.Change == "edit" && refused.Text is { } text && _timeline?.Find(refused.MessageId) is { } message)
        {
            Composer.EditRefused(message, text);
        }
        Context.ShowNotice(Strings.Format("ChangeRefused", ChangeName(refused.Change)));
    }

    private static string ChangeName(string change) => change switch
    {
        "edit" => Strings.Get("ChangeEdit"),
        "deletion" => Strings.Get("ChangeDeletion"),
        "reaction" => Strings.Get("ChangeReaction"),
        "pin" => Strings.Get("ChangePin"),
        "vote" => Strings.Get("ChangeVote"),
        "poll close" => Strings.Get("ChangePollClose"),
        "answer" => Strings.Get("ChangeAnswer"),
        "event change" => Strings.Get("ChangeEvent"),
        _ => Strings.Get("ChangeOther"),
    };
}
