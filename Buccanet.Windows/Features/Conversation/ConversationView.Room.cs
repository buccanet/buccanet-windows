using Buccanet.Sdk;
using Buccanet.Windows.Features.Contacts;
using Buccanet.Windows.Features.Gatherings;
using Buccanet.Windows.Features.Media;
using Buccanet.Windows.Features.RoomDetails;
using Buccanet.Windows.Features.Wallpapers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>The room's details and members, the media, polls and events inside bubbles, and files dropped on the room.</summary>
public sealed partial class ConversationView
{
    private async void OnRoomInfo(object sender, RoutedEventArgs e)
    {
        if (Room is not { } room) return;
        await RoomDetailsDialog.ShowAsync(Context, XamlRoot, room, OpenElsewhere);
        Wallpapers.Wallpapers.Apply(Wallpaper, room.RoomId);
        RefreshRows();
    }

    private async void OnInvite(object sender, RoutedEventArgs e)
    {
        if (Room is { } room) await InviteDialog.ShowAsync(Context, XamlRoot, room.RoomId);
    }

    public async void OpenMember(string deviceId)
    {
        if (Room is not { } room || room.Members.FirstOrDefault(m => m.DeviceId == deviceId) is not { } member) return;
        await MemberSheet.ShowAsync(Context, XamlRoot, room, member, roomId => OpenElsewhere(roomId));
    }

    public UIElement? Parts(ChatMessage message)
    {
        var panel = new StackPanel { Spacing = 6 };
        if (message.Attachments.Length > 0)
        {
            MediaParts.Add(panel, message, new MediaContext(Context, id => OpenMedia(message, id), () => VoicesAfter(message)));
        }
        if (message.LinkPreview is { } preview) panel.Children.Add(new LinkPreviewCard(preview));
        if (message.Contact is { } shared) panel.Children.Add(new ContactCard(message, shared, Context, roomId => OpenElsewhere(roomId)));
        if (message.Poll is { } poll) panel.Children.Add(new PollCard(message, poll, Context, Updated));
        if (message.Event is { } gathering) panel.Children.Add(new EventCard(message, gathering, Context, Room, Updated));
        return panel.Children.Count > 0 ? panel : null;
    }

    /// <summary>About 80% of the conversation's width, so short messages stay small and long ones wrap.</summary>
    public double BubbleMaxWidth => Math.Max(240, Scroller.ActualWidth * 0.8 - 48);

    public bool ReducedMotion => Design.SystemPreferences.ReducedMotion;

    /// <summary>The long messages opened whole in the open room; a bubble reused for another row asks again.</summary>
    private readonly HashSet<string> _expanded = new();

    public bool IsExpanded(string messageId) => _expanded.Contains(messageId);

    public void Expand(string messageId) => _expanded.Add(messageId);

    /// <summary>The voice messages after this one, which play in a row.</summary>
    private IEnumerable<(ChatMessage, AttachmentView)> VoicesAfter(ChatMessage message)
    {
        var messages = _timeline?.Messages ?? [];
        var index = messages.ToList().FindIndex(m => m.Id == message.Id);
        return messages.Skip(index + 1).SelectMany(m => m.Attachments.Where(a => a.Kind == AttachmentKind.Voice).Select(a => (m, a))).ToList();
    }

    /// <summary>Opens the viewer on an attachment, among every photo and video the room has loaded.</summary>
    public void OpenMedia(ChatMessage message, string attachmentId)
    {
        var media = (_timeline?.Messages ?? [])
            .SelectMany(m => m.Attachments.Where(a => a.Kind is AttachmentKind.Image or AttachmentKind.Video).Select(a => new ViewedMedia(m, a)))
            .ToList();
        var index = media.FindIndex(item => item.Attachment.Id == attachmentId);
        MediaViewer.Open(Context, XamlRoot, media, Math.Max(0, index));
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (Room?.MayWrite != true || !MediaPicker.CarriesFiles(e.DataView)) return;
        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = Localization.Strings.Get("DropCaption");
        DropOverlay.Visibility = Visibility.Visible;
    }

    private void OnDragLeave(object sender, DragEventArgs e) => DropOverlay.Visibility = Visibility.Collapsed;

    private async void OnDrop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        if (Room?.MayWrite != true) return;
        var deferral = e.GetDeferral();
        try
        {
            await Composer.SendDroppedAsync(e.DataView);
        }
        finally
        {
            deferral.Complete();
        }
    }
}
