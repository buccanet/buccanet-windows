using Buccanet.Sdk;

namespace Buccanet.Windows.Tests.Rules;

/// <summary>Messages and rooms built in memory for the rule tests, with only the fields a test names.</summary>
internal static class Samples
{
    public static ChatMessage Message(
        string id,
        ulong seq,
        string at,
        string sender = "dev-a",
        bool own = false,
        string text = "hello",
        SystemEvent? system = null,
        AttachmentView[]? attachments = null) =>
        new(
            "room", id, seq, sender, sender == "dev-a" ? "Ada Lovelace" : "Grace Hopper", DeviceKind.Human, text, at, own, false,
            [], false, own ? Delivery.Sent : null, null, null, false, null, false, [], false, false, attachments ?? [], false, null,
            null, system, null, null, 0, null, false);

    public static RoomInfo Room(ChatMessage? last = null, string? peer = null, string? draft = null, bool locked = false, uint unread = 0) =>
        new(
            "room", "Launch", new RoomPolicy(true, 50, 0), [], false, 1, null, 0, 0, unread, peer, false, NotificationLevel.Every, false, false, null,
            false, 0, last, draft, null, [], null, false, false, locked, [], null, null, false, 0, false, true, 0, null);

    public static AttachmentView Attachment(AttachmentKind kind) =>
        new("att", kind, "image/jpeg", null, 1000, 800, 600, null, [], TransferState.Ready, 1, 1);
}
