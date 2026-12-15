using Buccanet.Sdk;

namespace Buccanet.Windows.Rules;

/// <summary>What a room row says under its title, before the words are taken from the string catalogue.</summary>
public enum PreviewKind
{
    Empty,
    Locked,
    Draft,
    VoiceDraft,
    Text,
    Deleted,
    Photo,
    Video,
    Voice,
    Audio,
    File,
    Poll,
    Event,
    System,
    Unsupported,
}

/// <param name="Own">The person wrote it, so the row says "You: ".</param>
/// <param name="Author">The author's first name in groups, else empty.</param>
/// <param name="Body">The text to show after the author and the kind's word, already on one line.</param>
public sealed record Preview(PreviewKind Kind, bool Own, string Author, string Body);

/// <summary>Chooses a room row's preview: a lock hides it, a draft shows before the last message, and media say what they are.</summary>
public static class RoomListPreview
{
    /// <param name="voiceDraftMs">The length of a voice message the person recorded here and has not sent.</param>
    public static Preview For(RoomInfo room, ulong? voiceDraftMs = null)
    {
        if (room.Locked) return new Preview(PreviewKind.Locked, false, "", "");
        if (voiceDraftMs is { } length) return new Preview(PreviewKind.VoiceDraft, false, "", TimeLabels.Duration(TimeSpan.FromMilliseconds(length)));
        if (!string.IsNullOrWhiteSpace(room.Draft)) return new Preview(PreviewKind.Draft, false, "", FirstLine(room.Draft));
        if (room.LastMessage is not { } message) return new Preview(PreviewKind.Empty, false, "", "");
        var author = message.Own || message.System is not null || !IsGroup(room) ? "" : FirstName(message.AuthorName);
        return new Preview(Kind(message), message.Own && message.System is null, author, FirstLine(message.Text));
    }

    public static bool IsGroup(RoomInfo room) => room.Peer is null && !room.Devices;

    public static PreviewKind Kind(ChatMessage message)
    {
        if (message.Deleted) return PreviewKind.Deleted;
        if (message.System is not null) return PreviewKind.System;
        if (message.Unsupported) return PreviewKind.Unsupported;
        if (message.Poll is not null) return PreviewKind.Poll;
        if (message.Event is not null) return PreviewKind.Event;
        if (message.Attachments.Length == 0) return PreviewKind.Text;
        return message.Attachments[0].Kind switch
        {
            AttachmentKind.Image => PreviewKind.Photo,
            AttachmentKind.Video => PreviewKind.Video,
            AttachmentKind.Voice => PreviewKind.Voice,
            AttachmentKind.Audio => PreviewKind.Audio,
            _ => PreviewKind.File,
        };
    }

    public static string FirstName(string name)
    {
        var trimmed = name.Trim();
        var space = trimmed.IndexOfAny([' ', '\t']);
        return space < 0 ? trimmed : trimmed[..space];
    }

    /// <summary>How many characters a line that stands for a message shows before its ellipsis.</summary>
    public const int LineLength = 100;

    /// <summary>A text on one line, its line breaks turned into spaces, cut after about 100 characters.</summary>
    public static string OneLine(string? text) => Cut(string.Join(' ', Lines(text)));

    /// <summary>The first line of a text, cut after about 100 characters: what a room's row shows of its last message.</summary>
    public static string FirstLine(string? text) => Cut(Lines(text).FirstOrDefault() ?? "");

    private static string[] Lines(string? text) =>
        (text ?? "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>A line cut between two characters as a person sees them, never inside an emoji, with an ellipsis.</summary>
    private static string Cut(string line)
    {
        var characters = new System.Globalization.StringInfo(line);
        return characters.LengthInTextElements <= LineLength ? line : characters.SubstringByTextElements(0, LineLength).TrimEnd() + "…";
    }
}
