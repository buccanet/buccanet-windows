using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>
/// In a group, the photo of who wrote stands beside the first message of their run, and it opens their info, as their
/// name above the bubble does; the other messages of the run keep its place so the bubbles stay aligned.
/// </summary>
public sealed partial class MessageBubble
{
    /// <summary>The avatar's 40 px and the gap after it.</summary>
    private const double AvatarSpace = 48;

    private void ShowAvatar(ChatMessage message, RunPosition position)
    {
        var beside = !message.Own && message.System is null && _host?.Room is { } room && RoomListPreview.IsGroup(room);
        var shown = beside && position is RunPosition.Single or RunPosition.First;
        // Others' bubbles in a group stand after the avatar's place; the person's own keep the side gap Place gave them.
        if (beside) Bubble.Margin = new Thickness(AvatarSpace, 0, Bubble.Margin.Right, 0);
        ReactionPills.Margin = new Thickness(8 + (beside ? AvatarSpace : 0), -6, 8, 0);
        AuthorAvatar.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (!shown) return;
        AuthorPicture.DisplayName = message.AuthorName;
        AuthorPicture.ProfilePicture = null;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(AuthorAvatar, Strings.Format("AuthorAvatarName", message.AuthorName));
        var photo = _host?.Room?.Members.FirstOrDefault(member => member.DeviceId == message.SenderDeviceId)?.Photo;
        if (photo is not null) _ = LoadAvatarAsync(message.Id, photo);
    }

    private async Task LoadAvatarAsync(string messageId, string photoId)
    {
        if (_host is null) return;
        var picture = await Pictures.Photo(_host.Context.Session, photoId);
        if (_message?.Id == messageId) AuthorPicture.ProfilePicture = picture;
    }

    private void OnAuthorAvatar(object sender, RoutedEventArgs e)
    {
        if (_message is not null) _host?.OpenMember(_message.SenderDeviceId);
    }
}
