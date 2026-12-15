using Buccanet.Sdk;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// One message: own messages on the right in the accent surface, others on the left with their name once per run.
/// The time and ticks sit at the end of the last line, in a slot of fixed width, so a tick never changes the width.
/// </summary>
public sealed partial class MessageBubble : UserControl
{
    private const double SideGap = 64;
    private const double RunGap = 8;
    private IBubbleHost? _host;
    private ChatMessage? _message;

    /// <summary>The id of the message this bubble shows now; recycled bubbles show another one later.</summary>
    public string? MessageId => _message?.Id;
    private readonly ReactionStrip _reactions;

    public MessageBubble()
    {
        InitializeComponent();
        _reactions = new ReactionStrip(ReactionPills, message => _host?.OpenReactions(message));
        ManipulationMode = Swipeable;
        AttachSwipe();
        // A double tap the text marks handled, on a link or under the mouse, still reaches the bubble.
        AddHandler(DoubleTappedEvent, new Microsoft.UI.Xaml.Input.DoubleTappedEventHandler(OnDoubleTapped), true);
        // Touch and pen reaching a bubble are traced, to tell a gesture Windows never delivered from one the bubble ignored.
        AddHandler(PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, e) => TracePointer(e, "pressed")), true);
        AddHandler(PointerReleasedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, e) => TracePointer(e, "released")), true);
        AddHandler(TappedEvent, new Microsoft.UI.Xaml.Input.TappedEventHandler((_, e) => Core.TraceLog.Write($"bubble: tapped by {e.PointerDeviceType} on {MessageId}")), true);
    }

    public ChatMessage? Message => _message;

    private void TracePointer(Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e, string what)
    {
        var device = e.Pointer.PointerDeviceType;
        if (device != Microsoft.UI.Input.PointerDeviceType.Mouse) Core.TraceLog.Write($"bubble: {device} {what} on {MessageId}");
    }

    protected override Microsoft.UI.Xaml.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new Design.NamedAutomationPeer(this, Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.ListItem);

    public void Show(MessageRow row, IBubbleHost host)
    {
        _host = host;
        // A row reused for another message, as the list changes in the middle of a swipe, starts at its place.
        if (_message?.Id != row.Message.Id) ResetSwipe();
        _message = row.Message;
        var message = row.Message;
        Place(message.Own, row.Position);
        Bubble.MaxWidth = host.BubbleMaxWidth;
        ShowAuthor(message, row.ShowAuthor);
        ShowAvatar(message, row.Position);
        ForwardedLabel.Visibility = Shown(message.Forwarded);
        ShowQuote(message.ReplyTo);
        ShowParts(message);
        ShowMeta(message);
        ShowBody(message);
        ShowLength(message.Id);
        ShowFailure(message);
        UnsupportedNote.Visibility = Shown(message.Unsupported);
        _reactions.Show(message);
        ShowSelection();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, Spoken(message, host.Room));
    }

    private void Place(bool own, RunPosition position)
    {
        var alignment = own ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        Bubble.HorizontalAlignment = alignment;
        ReactionPills.HorizontalAlignment = alignment;
        Bubble.Margin = own ? new Thickness(SideGap, 0, 0, 0) : new Thickness(0, 0, SideGap, 0);
        var custom = own && _host?.Room is { } room ? Wallpapers.Wallpapers.OwnBubble(room.RoomId, ActualTheme) : null;
        CustomSurface.Background = custom;
        CustomSurface.Visibility = Shown(custom is not null);
        OwnSurface.Visibility = Shown(own && custom is null);
        OtherSurface.Visibility = Shown(!own);
        var corners = Corners(own, position);
        OwnSurface.CornerRadius = corners;
        CustomSurface.CornerRadius = corners;
        OtherSurface.CornerRadius = corners;
        FlashSurface.CornerRadius = corners;
        var startsRun = position is RunPosition.Single or RunPosition.First;
        Margin = new Thickness(0, startsRun ? RunGap : 0, 0, 0);
        OwnTail.Visibility = Shown(startsRun && own && custom is null);
        CustomTail.Visibility = Shown(startsRun && custom is not null);
        CustomTail.Fill = custom;
        OtherTail.Visibility = Shown(startsRun && !own);
    }

    /// <summary>
    /// Round corners, with the corners that join the neighbours of a run tighter on the author's side; the first
    /// bubble of a run meets its tail with a square corner.
    /// </summary>
    private static CornerRadius Corners(bool own, RunPosition position)
    {
        var round = (double)Application.Current.Resources["BubbleRadiusValue"];
        var joined = (double)Application.Current.Resources["BubbleJoinedRadiusValue"];
        var top = position is RunPosition.Middle or RunPosition.Last ? joined : 0;
        var bottom = position is RunPosition.First or RunPosition.Middle ? joined : round;
        return own ? new CornerRadius(round, top, bottom, round) : new CornerRadius(top, round, round, bottom);
    }

    private void ShowAuthor(ChatMessage message, bool shown)
    {
        var agent = message.AuthorKind == DeviceKind.Agent;
        AuthorText.Text = message.AuthorName;
        AgentAuthorText.Text = message.AuthorName;
        AuthorText.Visibility = Shown(shown && !agent);
        if (shown && !agent) AuthorText.Foreground = AuthorBrush(message);
        AgentAuthorText.Visibility = Shown(shown && agent);
    }

    /// <summary>The author's own colour, from the person id, readable in the bubble's theme; high contrast keeps its own.</summary>
    private Brush AuthorBrush(ChatMessage message)
    {
        if (Design.SystemPreferences.HighContrast) return (Brush)Application.Current.Resources["AuthorBrush"];
        var member = _host?.Room?.Members.FirstOrDefault(m => m.DeviceId == message.SenderDeviceId);
        var (light, dark) = AuthorColors.Palette[AuthorColors.Index(member?.PersonId ?? message.SenderDeviceId)];
        return new SolidColorBrush(Colour(ActualTheme == ElementTheme.Dark ? dark : light));
    }

    private static global::Windows.UI.Color Colour(string hex) => Microsoft.UI.ColorHelper.FromArgb(
        255, Convert.ToByte(hex.Substring(1, 2), 16), Convert.ToByte(hex.Substring(3, 2), 16), Convert.ToByte(hex.Substring(5, 2), 16));

    private void ShowQuote(Quote? quote)
    {
        if (quote is null && QuoteCard.Visibility == Visibility.Visible && QuoteCard.Tag as string == _message?.Id)
        {
            Core.TraceLog.Write($"bubble: {_message?.Id} drawn again without its quote");
        }
        QuoteCard.Tag = _message?.Id;
        QuoteCard.Visibility = Shown(quote is not null);
        if (quote is null) return;
        QuoteAuthor.Text = Quotes.Heading(quote, Strings.Get("You"));
        QuoteText.Text = quote.Deleted ? Strings.Get("MessageDeleted") : RoomListPreview.OneLine(quote.Excerpt);
        QuoteCard.IsEnabled = Quotes.Leads(quote);
    }

    private void ShowParts(ChatMessage message)
    {
        var parts = message.Deleted ? null : _host!.Parts(message);
        ContentHost.Content = parts;
        ContentHost.Visibility = Shown(parts is not null);
    }

    private void ShowMeta(ChatMessage message)
    {
        TimeText.Text = TimeLabels.Local(message.At) is { } at ? TimeLabels.Clock(at, Strings.Culture) : "";
        EditedText.Visibility = Shown(message.EditedAt is not null && !message.Deleted);
        StarMark.Visibility = Shown(message.Starred);
        PinMark.Visibility = Shown(message.Pinned);
        TimerMark.Visibility = Shown(message.ExpiresAtMs is not null);
        ShowDelivery(message.Own ? message.Delivery : null);
    }

    private void ShowDelivery(Delivery? delivery)
    {
        Ticks.Visibility = Shown(delivery is not null);
        PendingTick.Visibility = Shown(delivery == Delivery.Pending);
        SentTick.Visibility = Shown(delivery == Delivery.Sent);
        DeliveredTicks.Visibility = Shown(delivery == Delivery.Delivered);
        ReadTicks.Visibility = Shown(delivery == Delivery.Read);
        FailedTick.Visibility = Shown(delivery == Delivery.Failed);
    }

    private void ShowBody(ChatMessage message)
    {
        Meta.Measure(new global::Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var metaWidth = Meta.DesiredSize.Width + 6;
        IReadOnlyList<TextSpan> spans = message switch
        {
            { Deleted: true } => [new TextSpan(Strings.Get("MessageDeleted"), TextStyle.Italic)],
            { Poll: not null } or { Event: not null } or { Contact: not null } => [],
            { Unreadable: true } => [new TextSpan(message.Text, TextStyle.Italic)],
            _ => MessageInlines.Spans(message, _host!.Room),
        };
        var hasText = spans.Count > 0 && spans.Any(span => span.Text.Length > 0);
        Body.Visibility = Shown(hasText || ContentHost.Content is null);
        MessageInlines.Fill(Body, hasText ? spans : [], metaWidth, deviceId => _host?.OpenMember(deviceId));
        Body.FontSize = LargeEmojiSize(message.LargeEmoji);
        Body.ContextFlyout = null;
    }

    /// <summary>One to three emoji alone show larger, as the core counts them, so every client agrees.</summary>
    private static double LargeEmojiSize(uint count) => count switch
    {
        1 => 44,
        2 => 36,
        3 => 30,
        _ => (double)Application.Current.Resources["ControlContentThemeFontSize"],
    };

    private void ShowFailure(ChatMessage message)
    {
        var failed = DeliveryStates.OffersRetry(message);
        FailedActions.Visibility = Shown(failed);
        FailureText.Text = failed ? Strings.Get("SendFailed") : "";
    }

    private void ShowSelection()
    {
        var selecting = _host?.Selecting == true;
        SelectBox.Visibility = Shown(selecting);
        SelectBox.IsChecked = selecting && _message is not null && _host!.IsSelected(_message.Id);
    }

    /// <summary>What a screen reader says: who wrote it, the text as shown without its style markers, the time, how far it got and the reactions.</summary>
    private static string Spoken(ChatMessage message, RoomInfo? room)
    {
        var who = message.Own ? Strings.Get("You") : message.AuthorName;
        var text = message switch
        {
            { Deleted: true } => Strings.Get("MessageDeleted"),
            { Poll: { } poll } => poll.Question,
            { Event: { } gathering } => gathering.Info.Title,
            { Contact: { } contact } => contact.Name,
            _ => string.Concat(MessageInlines.Spans(message, room).Select(span => span.Text)),
        };
        var when = TimeLabels.Local(message.At) is { } at ? TimeLabels.Clock(at, Strings.Culture) : "";
        var state = message.Own && message.Delivery is { } delivery ? Strings.Get("Delivery" + delivery) : "";
        var reactions = message.Reactions.Length == 0 ? "" : Strings.Format("SpokenReactions", string.Join(", ", message.Reactions.Select(r => $"{r.Emoji} {r.Count}")));
        var marks = new[]
        {
            message.EditedAt is not null && !message.Deleted ? Strings.Get("SpokenEdited") : "",
            message.Starred ? Strings.Get("SpokenStarred") : "",
            message.Pinned ? Strings.Get("SpokenPinned") : "",
            message.ExpiresAtMs is not null ? Strings.Get("SpokenDisappears") : "",
        };
        return string.Join(", ", new[] { who, text, when, state, reactions }.Concat(marks).Where(part => part.Length > 0));
    }

    /// <summary>Draws the eye to this message after a jump: the highlight fades out over a second and a half.</summary>
    public void Flash()
    {
        if (!Rules.Motion.Moves(_host?.ReducedMotion == true)) return;
        var fade = new DoubleAnimation { From = 1, To = 0, Duration = Rules.Motion.Highlight, BeginTime = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(fade, FlashSurface);
        Storyboard.SetTargetProperty(fade, nameof(Opacity));
        var story = new Storyboard();
        story.Children.Add(fade);
        story.Begin();
    }

    private static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
}
