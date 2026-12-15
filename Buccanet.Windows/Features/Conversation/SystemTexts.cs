using Buccanet.Sdk;
using Buccanet.Windows.Localization;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>What happened to a room, worded as the quiet centred line the timeline shows.</summary>
public static class SystemTexts
{
    /// <param name="ownDeviceId">This device, whose own arrival reads You joined.</param>
    public static string Line(SystemEvent happened, string ownDeviceId) => happened switch
    {
        SystemEvent.MemberJoined joined when joined.DeviceId == ownDeviceId => Strings.Get("SystemJoinedYou"),
        SystemEvent.MemberJoined joined => Strings.Format("SystemJoined", joined.Name),
        SystemEvent.MemberLeft left => Strings.Format("SystemLeft", left.Name),
        SystemEvent.AdminAdded added => Strings.Format("SystemAdminAdded", added.Name),
        SystemEvent.AdminRemoved removed => Strings.Format("SystemAdminRemoved", removed.Name),
        SystemEvent.TitleChanged title => Strings.Format("SystemTitle", title.Title),
        SystemEvent.DescriptionChanged => Strings.Get("SystemDescription"),
        SystemEvent.PhotoChanged => Strings.Get("SystemPhoto"),
        SystemEvent.AdminsOnly only => Strings.Get(only.On ? "SystemAdminsOnlyOn" : "SystemAdminsOnlyOff"),
        SystemEvent.Disappearing disappearing => disappearing.Secs == 0
            ? Strings.Get("SystemDisappearingOff")
            : Strings.Format("SystemDisappearingOn", Disappearing(disappearing.Secs)),
        SystemEvent.HistorySharing sharing => Strings.Get(sharing.On ? "SystemHistoryOn" : "SystemHistoryOff"),
        SystemEvent.Approval approval => Strings.Get(approval.On ? "SystemApprovalOn" : "SystemApprovalOff"),
        SystemEvent.MemberLimit limit => Strings.Plural("SystemMemberLimit", limit.Max, limit.Max),
        SystemEvent.AgentBurst burst => Strings.Plural("SystemAgentBurst", burst.Burst, burst.Burst),
        _ => "",
    };

    /// <summary>A disappearing time as a person reads it: 24 hours, 7 days, 90 days, or off.</summary>
    public static string Disappearing(uint secs) => secs switch
    {
        0 => Strings.Get("DisappearingOff"),
        86_400 => Strings.Get("Disappearing24Hours"),
        604_800 => Strings.Get("Disappearing7Days"),
        7_776_000 => Strings.Get("Disappearing90Days"),
        < 60 => Strings.Plural("DisappearingSeconds", secs, secs),
        < 3_600 => Strings.Plural("DisappearingMinutes", secs / 60, secs / 60),
        < 86_400 => Strings.Plural("DisappearingHours", secs / 3_600, secs / 3_600),
        _ => Strings.Plural("DisappearingDays", secs / 86_400, secs / 86_400),
    };
}
