using Buccanet.Sdk;

namespace Buccanet.Windows.Features.Composer;

/// <summary>Where the composer hands what it sends: the conversation shows it at once.</summary>
public interface IComposerHost
{
    /// <summary>A message the person just queued, shown at once with its clock.</summary>
    void Queued(ChatMessage message);

    /// <summary>A message the person just changed, as an edit, shown in place.</summary>
    void Updated(ChatMessage message);

    /// <summary>Opens another room, as the fresh chat that takes over from one the other person left.</summary>
    void OpenRoom(string roomId);
}
