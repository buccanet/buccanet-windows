using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Rules;

namespace Buccanet.Windows.Features.RoomDetails;

/// <summary>What a room's members shared, newest first: photos and videos, links, and files.</summary>
public sealed record Shared(List<(ChatMessage Message, AttachmentView Attachment)> Media, List<(ChatMessage Message, string Link)> Links, List<(ChatMessage Message, AttachmentView File)> Files)
{
    private const int Pages = 10;

    /// <summary>Reads the room's history back a page at a time, up to five hundred messages.</summary>
    public static async Task<Shared> CollectAsync(Session session, string roomId)
    {
        var messages = new List<ChatMessage>();
        ulong? before = null;
        for (var page = 0; page < Pages; page++)
        {
            var read = await session.Client.MessagesPage(roomId, before, 50);
            messages.InsertRange(0, read.Messages);
            if (!read.MoreBefore || read.Messages.Length == 0) break;
            before = read.Messages[0].Seq;
        }
        return Of(messages);
    }

    public static Shared Of(IEnumerable<ChatMessage> messages)
    {
        var newest = messages.Where(m => !m.Deleted).Reverse().ToList();
        var media = newest.SelectMany(m => m.Attachments.Where(a => a.Kind is AttachmentKind.Image or AttachmentKind.Video).Select(a => (m, a))).ToList();
        var files = newest.SelectMany(m => m.Attachments.Where(a => a.Kind is AttachmentKind.File or AttachmentKind.Audio).Select(a => (m, a))).ToList();
        var links = newest.SelectMany(m => LinkDetector.Find(m.Text).Where(l => l.Kind == LinkKind.Web).Select(l => (m, l.Target))).ToList();
        return new Shared(media, links, files);
    }
}
