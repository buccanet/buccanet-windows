using System.Numerics;
using Buccanet.Sdk;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// The reaction pills under a bubble, in the order each emoji first appeared: emoji and count, the person's own
/// highlighted. A new pill grows from 0.85 to full size and a pill that goes shrinks and fades, in about 180 ms.
/// </summary>
public sealed class ReactionStrip(StackPanel panel, Action<ChatMessage> openDetails)
{
    private const int MaxPills = 6;
    private readonly Dictionary<string, ToggleButton> _pills = new();
    private string? _messageId;

    public void Show(ChatMessage message)
    {
        if (_messageId != message.Id)
        {
            panel.Children.Clear();
            _pills.Clear();
            _messageId = message.Id;
        }
        var shown = message.Deleted ? [] : message.Reactions.Take(MaxPills).ToList();
        foreach (var gone in _pills.Keys.Where(emoji => shown.All(r => r.Emoji != emoji)).ToList()) Leave(gone);
        for (var i = 0; i < shown.Count; i++) Place(shown[i], i, message);
        panel.Visibility = _pills.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Place(ReactionCount reaction, int index, ChatMessage message)
    {
        if (!_pills.TryGetValue(reaction.Emoji, out var pill))
        {
            pill = Pill(message);
            _pills[reaction.Emoji] = pill;
            panel.Children.Insert(Math.Min(index, panel.Children.Count), pill);
            Enter(pill, reaction.Emoji);
        }
        pill.Content = $"{reaction.Emoji} {reaction.Count.ToString(Strings.Culture)}";
        pill.IsChecked = reaction.Mine;
        pill.Tag = message;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(pill, Strings.Format("ReactionPillName", reaction.Emoji, reaction.Count));
    }

    private ToggleButton Pill(ChatMessage message)
    {
        var pill = new ToggleButton
        {
            Style = (Style)Application.Current.Resources["ChipStyle"],
            Padding = new Thickness(8, 2, 8, 2),
            MinHeight = 28,
            Tag = message,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(pill, "reaction");
        pill.SizeChanged += (_, e) => pill.CenterPoint = new Vector3((float)e.NewSize.Width / 2, (float)e.NewSize.Height / 2, 0);
        pill.Click += (sender, _) =>
        {
            var button = (ToggleButton)sender;
            button.IsChecked = !button.IsChecked;
            if (button.Tag is ChatMessage tagged) openDetails(tagged);
        };
        return pill;
    }

    private static void Enter(UIElement pill, string emoji)
    {
        if (!Rules.Motion.Moves(Design.SystemPreferences.ReducedMotion))
        {
            Core.TraceLog.Write($"pill {emoji}: shown without movement");
            return;
        }
        pill.ScaleTransition = new Vector3Transition { Duration = Rules.Motion.Pill };
        pill.OpacityTransition = new ScalarTransition { Duration = Rules.Motion.Pill };
        pill.Scale = new Vector3(Rules.Motion.PillFrom, Rules.Motion.PillFrom, 1);
        pill.Opacity = 0;
        Core.TraceLog.Write(FormattableString.Invariant($"pill {emoji}: enters from scale {pill.Scale.X} and opacity {pill.Opacity} over {Rules.Motion.Pill.TotalMilliseconds} ms"));
        pill.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            pill.Scale = Vector3.One;
            pill.Opacity = 1;
            Core.TraceLog.Write(FormattableString.Invariant($"pill {emoji}: goes to scale {pill.Scale.X} and opacity {pill.Opacity}"));
        });
    }

    private void Leave(string emoji)
    {
        var pill = _pills[emoji];
        _pills.Remove(emoji);
        if (!Rules.Motion.Moves(Design.SystemPreferences.ReducedMotion))
        {
            panel.Children.Remove(pill);
            Core.TraceLog.Write($"pill {emoji}: removed without movement");
            return;
        }
        pill.Scale = new Vector3(Rules.Motion.PillFrom, Rules.Motion.PillFrom, 1);
        pill.Opacity = 0;
        Core.TraceLog.Write(FormattableString.Invariant($"pill {emoji}: leaves to scale {pill.Scale.X} and opacity {pill.Opacity} over {Rules.Motion.Pill.TotalMilliseconds} ms"));
        var timer = pill.DispatcherQueue.CreateTimer();
        timer.Interval = Rules.Motion.Pill;
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            panel.Children.Remove(pill);
            Core.TraceLog.Write($"pill {emoji}: removed");
        };
        timer.Start();
    }
}
