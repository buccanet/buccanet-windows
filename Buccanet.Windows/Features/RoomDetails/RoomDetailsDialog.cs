using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Media;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Buccanet.Windows.Features.RoomDetails;

/// <summary>What the room details hand back: a message to open, or a member's direct chat.</summary>
public sealed record RoomDetailsResult(string? RoomId, string? MessageId);

/// <summary>
/// The room's details: photo, title and description, members with admin badges and verified marks, what was shared,
/// starred messages, notifications, lock, wallpaper, and for admins the settings and join requests. Actions on
/// members follow the person's role.
/// </summary>
public sealed partial class RoomDetailsDialog
{
    private readonly ShellContext _context;
    private readonly ContentDialog _dialog;
    private readonly StackPanel _body = new() { Spacing = 16, Width = 520 };
    private RoomInfo _room;
    private RoomDetailsResult? _result;

    private RoomDetailsDialog(ShellContext context, XamlRoot root, RoomInfo room)
    {
        _context = context;
        _room = room;
        _dialog = new ContentDialog
        {
            Title = RoomDirectory.DisplayName(room) ?? Strings.Get("UntitledRoom"),
            Content = new ScrollViewer { Content = _body, MaxHeight = 620 },
            CloseButtonText = Strings.Get("Close"),
            XamlRoot = root,
        };
        _dialog.Resources["ContentDialogMaxWidth"] = 600.0;
    }

    private Session Session => _context.Session;

    public static async Task<RoomDetailsResult?> ShowAsync(ShellContext context, XamlRoot root, RoomInfo room)
    {
        var details = new RoomDetailsDialog(context, root, room);
        details.Render();
        await details._dialog.ShowAsync();
        return details._result;
    }

    private void Render()
    {
        _body.Children.Clear();
        _body.Children.Add(Identity());
        _body.Children.Add(Personal());
        if (_room.Admin && RoomPreview.IsGroup(_room)) _body.Children.Add(AdminSettings());
        _body.Children.Add(SharedSection());
        _body.Children.Add(Members());
        if (_room.Admin) _body.Children.Add(Requests());
        _body.Children.Add(LeaveButton());
    }

    private void Close(RoomDetailsResult result)
    {
        _result = result;
        _dialog.Hide();
    }

    private async Task Refresh(Task<RoomInfo> change)
    {
        _room = await change;
        Render();
    }

    private StackPanel Identity()
    {
        var name = RoomDirectory.DisplayName(_room) ?? Strings.Get("UntitledRoom");
        var picture = new PersonPicture { DisplayName = name, Width = 96, Height = 96 };
        _ = LoadPhoto(picture);
        var panel = new StackPanel { Spacing = 8, Children = { picture } };
        var editable = _room.Admin && RoomPreview.IsGroup(_room);
        if (editable)
        {
            panel.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children = { Button("RoomPhotoChange", async () => await ChangePhotoAsync()), Button("RoomPhotoRemove", () => Refresh(Session.Client.SetRoomPhoto(_room.RoomId, []))) },
            });
        }
        var title = new TextBox { Header = Strings.Get("RoomName"), Text = _room.Title ?? "", IsReadOnly = !editable, MaxLength = 100 };
        var description = new TextBox { Header = Strings.Get("RoomDescription"), Text = _room.Description ?? "", IsReadOnly = !editable, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 1000 };
        panel.Children.Add(title);
        panel.Children.Add(description);
        if (editable)
        {
            panel.Children.Add(Button("Save", async () =>
            {
                if (title.Text.Trim() != (_room.Title ?? "")) _room = await Session.Client.RenameRoom(_room.RoomId, title.Text.Trim());
                if (description.Text.Trim() != (_room.Description ?? "")) _room = await Session.Client.SetRoomDescription(_room.RoomId, description.Text.Trim());
                Render();
            }));
        }
        return panel;
    }

    private async Task LoadPhoto(PersonPicture picture) => picture.ProfilePicture = await Pictures.Room(Session, _room);

    /// <summary>A picture cropped to a centred square and encoded under 64 KB, as the room's photo.</summary>
    private async Task ChangePhotoAsync()
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.PicturesLibrary, ViewMode = PickerViewMode.Thumbnail };
        foreach (var type in new[] { ".jpg", ".jpeg", ".png", ".webp", ".bmp" }) picker.FileTypeFilter.Add(type);
        InitializeWithWindow.Initialize(picker, _context.WindowHandle);
        if (await picker.PickSingleFileAsync() is not { } file) return;
        using var source = await file.OpenReadAsync();
        var decoder = await global::Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(source);
        var square = ImageEdits.None with { Crop = UnitRect.CentredSquare(decoder.OrientedPixelWidth, decoder.OrientedPixelHeight) };
        foreach (var side in new[] { MediaRules.RoomPhotoSide, 384, 256 })
        {
            var (jpeg, _, _, _) = await MediaPreparation.EncodePicture(source, square, side);
            if (jpeg.Length > MediaRules.RoomPhotoBytes) continue;
            await Refresh(Session.Client.SetRoomPhoto(_room.RoomId, jpeg));
            return;
        }
    }

    private StackPanel Members()
    {
        var panel = Section("RoomMembers");
        foreach (var member in _room.Members.OrderByDescending(m => m.Admin).ThenBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var marks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            marks.Children.Add(new TextBlock { Text = member.Own ? Strings.Format("MemberYou", member.Name) : member.Name });
            if (member.Verified) marks.Children.Add(new FontIcon { Glyph = Glyphs.Verified, FontSize = 14 });
            if (member.Admin) marks.Children.Add(new InfoBadge { Style = (Style)Application.Current.Resources["AttentionValueInfoBadgeStyle"], Value = -1 });
            if (member.Admin) marks.Children.Add(new TextBlock { Text = Strings.Get("MemberAdmin"), Style = (Style)Application.Current.Resources["MetaTextStyle"] });
            var row = new Button { Content = marks, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(row, Strings.Format(member.Admin ? "MemberRowAdmin" : "MemberRow", member.Name));
            row.Click += async (_, _) =>
            {
                _dialog.Hide();
                await MemberSheet.ShowAsync(_context, _dialog.XamlRoot, _room, member, roomId => _result = new RoomDetailsResult(roomId, null));
            };
            panel.Children.Add(row);
        }
        return panel;
    }

    private StackPanel Requests()
    {
        var panel = Section("RoomRequests");
        var waiting = Session.Pending.Where(p => p.RoomId == _room.RoomId).ToList();
        if (waiting.Count == 0) panel.Children.Add(new TextBlock { Text = Strings.Get("RoomRequestsNone"), Style = (Style)Application.Current.Resources["SecondaryTextStyle"] });
        foreach (var request in waiting)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(new TextBlock { Text = request.Name, VerticalAlignment = VerticalAlignment.Center, MinWidth = 160 });
            var letIn = Button("RequestLetIn", async () => { await Session.DecideAsync(request, true); Render(); });
            letIn.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
            row.Children.Add(letIn);
            row.Children.Add(Button("RequestDecline", async () => { await Session.DecideAsync(request, false); Render(); }));
            panel.Children.Add(row);
        }
        return panel;
    }

    private Button LeaveButton()
    {
        var leave = new Button { Content = Strings.Get("RoomLeave"), Style = (Style)Application.Current.Resources["DangerButtonStyle"] };
        leave.Click += async (_, _) =>
        {
            var root = _dialog.XamlRoot;
            _dialog.Hide();
            var body = new TextBlock { Text = Strings.Get("RoomLeaveBody"), TextWrapping = TextWrapping.Wrap };
            if (await Dialogs.Ask(root, Strings.Get("RoomLeave"), body, Strings.Get("RoomLeave"), destructive: true))
            {
                _context.Try(async () =>
                {
                    await Session.Client.LeaveRoom(_room.RoomId);
                    await Session.RefreshRoomsAsync();
                });
            }
        };
        return leave;
    }

    private static StackPanel Section(string key) => new()
    {
        Spacing = 6,
        Children = { new TextBlock { Text = Strings.Get(key), Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] } },
    };

    private Button Button(string key, Func<Task> action)
    {
        var button = new Button { Content = Strings.Get(key) };
        button.Click += (_, _) => _context.Try(action);
        return button;
    }
}
