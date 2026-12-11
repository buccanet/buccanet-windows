using Buccanet.Sdk;
using Buccanet.Windows.Localization;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>The notification levels a room offers, in the order the person reads them.</summary>
public static class NotificationLevels
{
    public static readonly NotificationLevel[] All =
        [NotificationLevel.Every, NotificationLevel.Mentions, NotificationLevel.TenMinutes, NotificationLevel.Hourly, NotificationLevel.Off];

    public static string Label(NotificationLevel level) => level switch
    {
        NotificationLevel.Every => Strings.Get("NotifyEvery"),
        NotificationLevel.Mentions => Strings.Get("NotifyMentions"),
        NotificationLevel.TenMinutes => Strings.Get("NotifyTenMinutes"),
        NotificationLevel.Hourly => Strings.Get("NotifyHourly"),
        _ => Strings.Get("NotifyOff"),
    };
}
