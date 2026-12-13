using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Conversation;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;

namespace Buccanet.Windows.Features.Rooms;

/// <summary>The words of a room's preview: who wrote it, then its text or what kind of message it is.</summary>
public static class PreviewTexts
{
    /// <param name="ownDeviceId">This device, so its own arrival reads You joined.</param>
    public static string Line(Preview preview, ChatMessage? last, string ownDeviceId)
    {
        var body = preview.Kind switch
        {
            PreviewKind.Empty => Strings.Get("PreviewEmpty"),
            PreviewKind.Locked => Strings.Get("PreviewLocked"),
            PreviewKind.VoiceDraft => Strings.Format("PreviewVoiceDraft", preview.Body),
            PreviewKind.Deleted => Strings.Get("MessageDeleted"),
            PreviewKind.System when last?.System is { } system => SystemTexts.Line(system, ownDeviceId),
            PreviewKind.Poll when last?.Poll is { } poll => poll.Question,
            PreviewKind.Event when last?.Event is { } gathering => gathering.Info.Title,
            _ when preview.Body.Length > 0 => preview.Body,
            _ => KindWord(preview.Kind),
        };
        if (preview.Own) return Strings.Format("PreviewYou", body);
        return preview.Author.Length > 0 ? Strings.Format("PreviewAuthor", preview.Author, body) : body;
    }

    public static string? Glyph(PreviewKind kind) => kind switch
    {
        PreviewKind.Photo => Glyphs.Photo,
        PreviewKind.Video => Glyphs.Video,
        PreviewKind.Voice or PreviewKind.VoiceDraft => Glyphs.Microphone,
        PreviewKind.Audio => Glyphs.Play,
        PreviewKind.File => Glyphs.Document,
        PreviewKind.Poll => Glyphs.Poll,
        PreviewKind.Event => Glyphs.Calendar,
        PreviewKind.Locked => Glyphs.Lock,
        _ => null,
    };

    private static string KindWord(PreviewKind kind) => kind switch
    {
        PreviewKind.Photo => Strings.Get("KindPhoto"),
        PreviewKind.Video => Strings.Get("KindVideo"),
        PreviewKind.Voice => Strings.Get("KindVoice"),
        PreviewKind.Audio => Strings.Get("KindAudio"),
        PreviewKind.File => Strings.Get("KindFile"),
        _ => "",
    };
}
