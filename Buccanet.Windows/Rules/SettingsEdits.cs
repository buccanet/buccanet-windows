using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

/// <summary>A change of one of a room's settings, the others left as they stand.</summary>
public static class SettingsEdits
{
    public static SettingsEdit Writers(bool adminsOnly) => new(adminsOnly, null, null, null, null, null);

    public static SettingsEdit Disappearing(uint secs) => new(null, secs, null, null, null, null);

    public static SettingsEdit History(bool share) => new(null, null, share, null, null, null);

    /// <summary>Whether an admin lets each new member in; turned off, the people waiting to join come in.</summary>
    public static SettingsEdit Approval(bool approval) => new(null, null, null, approval, null, null);

    /// <summary>The settings a new group starts with.</summary>
    public static SettingsEdit Group(bool adminsOnly, uint disappearingSecs, bool share) => new(adminsOnly, disappearingSecs, share, null, null, null);
}
