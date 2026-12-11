using System.Globalization;

namespace Buccanet.Windows.Rules;

/// <summary>How far a moment lies from today, which decides how the app words it.</summary>
public enum DayDistance
{
    Today,
    Yesterday,
    ThisWeek,
    ThisYear,
    Older,
}

/// <summary>
/// Times as the person reads them: the time of day for today, then "Yesterday", the weekday within a week and a
/// short date after that. The words for today and yesterday come from the string catalogue.
/// </summary>
public static class TimeLabels
{
    /// <summary>The local moment of a message's RFC 3339 time, or null when the core gave none.</summary>
    public static DateTime? Local(string at)
    {
        if (string.IsNullOrEmpty(at)) return null;
        return DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment)
            ? moment.ToLocalTime().DateTime
            : null;
    }

    public static DateTime FromUnixMs(ulong ms) => DateTimeOffset.FromUnixTimeMilliseconds((long)ms).ToLocalTime().DateTime;

    public static ulong ToUnixMs(DateTime local) => (ulong)new DateTimeOffset(local).ToUnixTimeMilliseconds();

    public static DayDistance Distance(DateTime local, DateTime now)
    {
        var days = (now.Date - local.Date).Days;
        if (days <= 0) return DayDistance.Today;
        if (days == 1) return DayDistance.Yesterday;
        if (days < 7) return DayDistance.ThisWeek;
        return local.Year == now.Year ? DayDistance.ThisYear : DayDistance.Older;
    }

    /// <summary>The time a bubble shows, in the culture's short time pattern.</summary>
    public static string Clock(DateTime local, CultureInfo culture) => local.ToString("t", culture);

    /// <summary>The time a room row shows: a clock today, the word for yesterday, a weekday, then a short date.</summary>
    public static string RoomTime(DateTime local, DateTime now, CultureInfo culture, string yesterday) => Distance(local, now) switch
    {
        DayDistance.Today => Clock(local, culture),
        DayDistance.Yesterday => yesterday,
        DayDistance.ThisWeek => culture.DateTimeFormat.GetDayName(local.DayOfWeek),
        _ => local.ToString("d", culture),
    };

    /// <summary>The label of a date separator in the conversation.</summary>
    public static string DayLabel(DateTime local, DateTime now, CultureInfo culture, string today, string yesterday) => Distance(local, now) switch
    {
        DayDistance.Today => today,
        DayDistance.Yesterday => yesterday,
        DayDistance.ThisWeek => culture.DateTimeFormat.GetDayName(local.DayOfWeek),
        DayDistance.ThisYear => local.ToString(culture.DateTimeFormat.MonthDayPattern, culture),
        _ => local.ToString("D", culture),
    };

    /// <summary>How long until the next midnight, when every contextual time must be worded again.</summary>
    public static TimeSpan UntilMidnight(DateTime now) => now.Date.AddDays(1) - now;

    /// <summary>A length such as a voice message's, as m:ss, or h:mm:ss past an hour.</summary>
    public static string Duration(TimeSpan length)
    {
        if (length < TimeSpan.Zero) length = TimeSpan.Zero;
        return length.TotalHours >= 1
            ? $"{(int)length.TotalHours}:{length.Minutes:00}:{length.Seconds:00}"
            : $"{(int)length.TotalMinutes}:{length.Seconds:00}";
    }
}
