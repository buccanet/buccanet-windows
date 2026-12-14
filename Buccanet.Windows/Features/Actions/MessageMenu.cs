using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Actions;

/// <summary>The commands a message's menu can run; the conversation carries them out.</summary>
public interface IMessageCommands
{
    void React(ChatMessage message, string emoji);
    void MoreReactions(ChatMessage message, FrameworkElement anchor);
    void Reply(ChatMessage message);
    void ReplyPrivately(ChatMessage message);
    void Copy(ChatMessage message);
    void Forward(ChatMessage message, MessageActions allowed);
    void Star(ChatMessage message);
    void Pin(ChatMessage message);
    void Edit(ChatMessage message);
    void Info(ChatMessage message);
    void Select(ChatMessage message);
    void Delete(ChatMessage message, MessageActions allowed);
}

/// <summary>
/// A message's menu: the quick reactions and "more" in a bar on top, then Reply, Reply privately, Copy, Forward, Star,
/// Pin, Edit, Info, Select and Delete, offering only what <c>message_actions</c> allows now.
/// </summary>
public static class MessageMenu
{
    private static readonly FontFamily EmojiFont = new("Segoe UI Emoji");

    public static CommandBarFlyout Build(ChatMessage message, MessageActions allowed, IMessageCommands commands, FrameworkElement anchor)
    {
        var flyout = new CommandBarFlyout { AlwaysExpanded = true, Placement = FlyoutPlacementMode.TopEdgeAlignedLeft };
        if (allowed.React) AddReactions(flyout, message, commands, anchor);
        Add(flyout, allowed.Reply, "ActionReply", Glyphs.Reply, () => commands.Reply(message));
        Add(flyout, allowed.ReplyPrivately, "ActionReplyPrivately", Glyphs.Lock, () => commands.ReplyPrivately(message));
        Add(flyout, allowed.Copy, "ActionCopy", Glyphs.Copy, () => commands.Copy(message));
        Add(flyout, allowed.Forward, "ActionForward", Glyphs.Forward, () => commands.Forward(message, allowed));
        Add(flyout, !message.Deleted && message.Seq > 0, message.Starred ? "ActionUnstar" : "ActionStar", message.Starred ? Glyphs.StarFilled : Glyphs.Star, () => commands.Star(message));
        Add(flyout, allowed.Pin, message.Pinned ? "ActionUnpin" : "ActionPin", message.Pinned ? Glyphs.Unpin : Glyphs.Pin, () => commands.Pin(message));
        Add(flyout, allowed.Edit, "ActionEdit", Glyphs.Edit, () => commands.Edit(message));
        Add(flyout, message.Own && message.Seq > 0, "ActionInfo", Glyphs.Info, () => commands.Info(message));
        Add(flyout, message.Seq > 0, "ActionSelect", Glyphs.Select, () => commands.Select(message));
        Add(flyout, message.Seq > 0, "ActionDelete", Glyphs.Delete, () => commands.Delete(message, allowed));
        return flyout;
    }

    private static void AddReactions(CommandBarFlyout flyout, ChatMessage message, IMessageCommands commands, FrameworkElement anchor)
    {
        var mine = message.Reactions.FirstOrDefault(r => r.Mine)?.Emoji;
        for (var index = 0; index < RoomRules.QuickReactions.Length; index++)
        {
            var emoji = RoomRules.QuickReactions[index];
            var button = new AppBarButton
            {
                Icon = new FontIcon { Glyph = emoji, FontFamily = EmojiFont, FontSize = 20 },
                Label = emoji,
                LabelPosition = CommandBarLabelPosition.Collapsed,
                IsCompact = true,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, $"react-{index + 1}");
            if (emoji == mine) button.Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"];
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, Strings.Format(emoji == mine ? "ReactionTakeBack" : "ReactionWith", emoji));
            button.Click += (_, _) =>
            {
                // A primary command keeps the flyout open; a reaction is a final choice, so the menu goes.
                flyout.Hide();
                commands.React(message, emoji);
            };
            flyout.PrimaryCommands.Add(button);
        }
        var more = new AppBarButton { Icon = new FontIcon { Glyph = Glyphs.Add }, Label = Strings.Get("ReactionMore"), LabelPosition = CommandBarLabelPosition.Collapsed };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(more, "react-more");
        more.Click += (_, _) =>
        {
            // The catalogue opens once the menu has closed: a flyout shown while another closes fails.
            void Open(object? sender, object args)
            {
                flyout.Closed -= Open;
                commands.MoreReactions(message, anchor);
            }
            flyout.Closed += Open;
            flyout.Hide();
        };
        flyout.PrimaryCommands.Add(more);
    }

    private static void Add(CommandBarFlyout flyout, bool allowed, string key, string glyph, Action action)
    {
        if (!allowed) return;
        var button = new AppBarButton { Label = Strings.Get(key), Icon = new FontIcon { Glyph = glyph } };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, "action-" + key["Action".Length..].ToLowerInvariant());
        button.Click += (_, _) => action();
        flyout.SecondaryCommands.Add(button);
    }
}
