using Buccanet.Sdk;

namespace Buccanet.Windows.Core;

/// <summary>
/// What the app says about a failed call. The core's reason is written for developers, so the person reads a
/// sentence chosen from the failure's stable code: this names its key in the string catalogue.
/// </summary>
public static class Failures
{
    public const string Network = "network";
    public const string RelayUnavailable = "relay_unavailable";
    public const string RoomFull = "room_full";
    public const string RateLimited = "rate_limited";
    public const string AlreadyMember = "already_member";
    public const string HandleUnknown = "handle_unknown";
    public const string AdminPending = "admin_pending";
    public const string AttachmentTooLarge = "attachment_too_large";
    public const string LastAdmin = "last_admin";
    public const string SuccessorNotReady = "successor_not_ready";
    public const string InviteExpired = "invite_expired";
    public const string NotFound = "not_found";

    /// <summary>The stable code of a core failure, or null for a failure that carries none.</summary>
    public static string? Code(Exception error) => (error as BuccanetException.Failed)?.code;

    /// <summary>The key of the sentence the person reads for a failure.</summary>
    public static string Key(Exception error) => Code(error) switch
    {
        Network => "FailureNetwork",
        RelayUnavailable => "FailureRelayUnavailable",
        RoomFull => "FailureRoomFull",
        RateLimited => "FailureRateLimited",
        AlreadyMember => "FailureAlreadyMember",
        HandleUnknown => "FailureHandleUnknown",
        AdminPending => "FailureAdminPending",
        AttachmentTooLarge => "FailureAttachmentTooLarge",
        LastAdmin => "FailureLastAdmin",
        InviteExpired => "FailureInviteExpired",
        _ => "FailureOther",
    };
}
