using Buccanet.Sdk;
using Buccanet.Windows.Features.Notifications;
using Microsoft.UI.Dispatching;

namespace Buccanet.Windows.Features.Gatherings;

/// <summary>
/// A local reminder fifteen minutes before an event the person goes to or may go to, shown as a notification while
/// the app runs; a change of answer or a cancellation takes it back.
/// </summary>
public static class EventReminders
{
    private static readonly TimeSpan Ahead = TimeSpan.FromMinutes(15);
    private static readonly Dictionary<string, DispatcherQueueTimer> Timers = new();

    public static void Follow(ChatMessage message)
    {
        if (Timers.Remove(message.Id, out var old)) old.Stop();
        if (message.Event is not { } gathering || gathering.Info.Cancelled) return;
        if (gathering.Mine is not (RsvpAnswer.Going or RsvpAnswer.Maybe)) return;
        if (!DateTimeOffset.TryParse(gathering.Info.StartsAt, out var start)) return;
        var wait = start - Ahead - DateTimeOffset.Now;
        if (wait <= TimeSpan.Zero || wait > TimeSpan.FromDays(7)) return;
        var timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = wait;
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            Timers.Remove(message.Id);
            Toasts.Reminder(message.RoomId, gathering.Info.Title, EventCard.When(gathering.Info));
        };
        Timers[message.Id] = timer;
        timer.Start();
    }
}
