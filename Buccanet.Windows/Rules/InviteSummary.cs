using System.Globalization;

namespace Buccanet.Windows.Rules;

/// <summary>What the join dialog says about a group from its invite link, before the person joins.</summary>
public static class InviteSummary
{
    /// <summary>The moment the link stops working, from the relay's ISO 8601 date; null when it sent none readable.</summary>
    public static DateTimeOffset? ExpiresAt(string iso) =>
        DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;

    /// <summary>The key of the line saying how the person gets in: an admin decides, or the link lets them in.</summary>
    public static string DoorKey(bool approval) => approval ? "JoinApproval" : "JoinOpen";

    /// <summary>The key of the count of people in the group, singular for one.</summary>
    public static string MembersKey(uint count) => count == 1 ? "JoinMembersOne" : "JoinMembersMany";

    /// <summary>Whether the text is worth asking the relay about: blank text is not.</summary>
    public static bool Worth(string link) => link.Trim().Length > 0;
}
