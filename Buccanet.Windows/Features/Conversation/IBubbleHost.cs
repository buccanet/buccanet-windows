using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Microsoft.UI.Xaml;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>What a bubble asks of the conversation that shows it: the room, and every action on a message.</summary>
public interface IBubbleHost
{
    ShellContext Context { get; }
    RoomInfo? Room { get; }

    /// <summary>The widest a bubble grows: about 80% of the conversation's width.</summary>
    double BubbleMaxWidth { get; }
    bool Selecting { get; }
    bool IsSelected(string messageId);
    void ToggleSelected(ChatMessage message);
    void Retry(ChatMessage message);
    void Discard(ChatMessage message);
    void OpenMenu(MessageBubble bubble, ChatMessage message, global::Windows.Foundation.Point? at);
    void QuickReact(ChatMessage message);
    void OpenReactions(ChatMessage message);
    void ReplyTo(ChatMessage message);
    void JumpTo(string messageId);

    /// <summary>Opens another room at one of its messages, as a quote a private reply brought from there.</summary>
    void OpenAt(string roomId, string messageId);
    void OpenMember(string deviceId);
    void OpenMedia(ChatMessage message, string attachmentId);

    /// <summary>Whether the person opened a long message whole with Read more, while the room stays open.</summary>
    bool IsExpanded(string messageId);
    void Expand(string messageId);

    /// <summary>Whether the person asked Windows for fewer animations.</summary>
    bool ReducedMotion { get; }

    /// <summary>The media, poll or event a message carries, drawn inside its bubble; null for a text.</summary>
    UIElement? Parts(ChatMessage message);
}
