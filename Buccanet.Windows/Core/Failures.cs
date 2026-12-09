using Buccanet.Sdk;

namespace Buccanet.Windows.Core;

/// <summary>
/// What the app says about a failed call. The core's reason is written for developers, so the person reads a
/// sentence chosen from the failure's stable code.
/// </summary>
public static class Failures
{
    public const string Network = "network";
    public const string RelayUnavailable = "relay_unavailable";
    public const string RoomFull = "room_full";
    public const string RateLimited = "rate_limited";
    public const string AlreadyMember = "already_member";
    public const string HandleUnknown = "handle_unknown";

    /// <summary>The stable code of a core failure, or null for a failure that carries none.</summary>
    public static string? Code(Exception error) => (error as BuccanetException.Failed)?.code;

    public static string Text(Exception error) => Code(error) switch
    {
        Network => "Buccanet can't reach the relay right now. It keeps trying and catches up when you're back online.",
        RelayUnavailable => "The relay isn't answering right now. Try again in a moment.",
        RoomFull => "This room is full.",
        RateLimited => "Too many tries for now. Try again in a while.",
        AlreadyMember => "You're already in this room.",
        HandleUnknown => "That name was used, expired or mistyped. Ask your friend for a new one: a name works once, for 10 minutes.",
        _ => "That didn't work. Try again.",
    };
}
