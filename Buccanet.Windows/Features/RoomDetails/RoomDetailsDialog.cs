using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Design;
using Buccanet.Windows.Features.Media;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Features.Rooms;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.RoomDetails;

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
    private readonly Action<string, string?> _open;
    private RoomInfo _room;

    private RoomDetailsDialog(ShellContext context, XamlRoot root, RoomInfo room, Action<string, string?> open)
    {
        _context = context;
        _room = room;
        _open = open;
        _dialog = new ContentDialog
        {
            Title = RoomListPreview.IsGroup(room) ? RoomNames.Of(room) : Strings.Get("ContactInfo"),
            Content = new ScrollViewer { Content = _body, MaxHeight = 620 },
            CloseButtonText = Strings.Get("Close"),
            XamlRoot = root,
        };
        _dialog.Resources["ContentDialogMaxWidth"] = 600.0;
    }

    private Session Session => _context.Session;

    /// <param name="open">Opens a room, at a message when one is named, as a starred message or a member's chat.</param>
    public static async Task ShowAsync(ShellContext context, XamlRoot root, RoomInfo room, Action<string, string?> open)
    {
        var details = new RoomDetailsDialog(context, root, room, open);
        details.Render();
        await details._dialog.ShowAsync();
    }

    private void Render()
    {
        _body.Children.Clear();
        if (!IsGroup)
        {
            RenderContactInfo();
            return;
        }
        _body.Children.Add(Identity());
        _body.Children.Add(Personal());
        if (RoomListPreview.IsGroup(_room)) _body.Children.Add(GroupSettings());
        _body.Children.Add(SharedSection());
        _body.Children.Add(Members());
        if (_room.Admin) _body.Children.Add(Requests());
        if (_room.Admin && RoomListPreview.IsGroup(_room)) _body.Children.Add(InviteLinks());
        _body.Children.Add(LeaveButton());
    }

    private void OpenAndClose(string roomId, string? messageId)
    {
        _dialog.Hide();
        _open(roomId, messageId);
    }

    private async Task Refresh(Task<RoomInfo> change)
    {
        _room = await change;
        Render();
    }

    private StackPanel Identity()
    {
        var name = RoomNames.Of(_room);
        var picture = new PersonPicture { DisplayName = name, Width = 96, Height = 96 };
        _ = LoadPhoto(picture);
        var panel = new StackPanel { Spacing = 8, Children = { picture } };
        var editable = _room.Admin && RoomListPreview.IsGroup(_room);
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
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(title, "room-name-field");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(description, "room-description-field");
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
        if (await SquarePhotoPicker.PickAsync(_context) is { } jpeg) await Refresh(Session.Client.SetRoomPhoto(_room.RoomId, jpeg));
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
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(row, "member");
            var spoken = Strings.Format(member.Admin ? "MemberRowAdmin" : "MemberRow", member.Name);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(row, member.Verified ? Strings.Format("MemberRowVerified", spoken) : spoken);
            row.Click += async (_, _) =>
            {
                _dialog.Hide();
                await MemberSheet.ShowAsync(_context, _dialog.XamlRoot, _room, member, roomId => _open(roomId, null));
            };
            panel.Children.Add(row);
        }
        return panel;
    }

    private StackPanel Requests()
    {
        var panel = Section("RoomRequests");
        var waiting = Session.Pending.Of(_room.RoomId).ToList();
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
        var key = IsGroup ? "RoomLeave" : "ChatDelete";
        var leave = new Button { Content = Strings.Get(key), Style = (Style)Application.Current.Resources["DangerButtonStyle"] };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(leave, key);
        leave.Click += async (_, _) =>
        {
            var root = _dialog.XamlRoot;
            _dialog.Hide();
            await LeaveAsync(root);
        };
        return leave;
    }

    /// <summary>
    /// Leaves the room, or deletes a direct chat from this device, which is the same leave underneath, after a
    /// confirmation that says what happens.
    /// </summary>
    private async Task LeaveAsync(XamlRoot root)
    {
        var key = IsGroup ? "RoomLeave" : "ChatDelete";
        var said = IsGroup && RoomRules.Alone(_room) ? "RoomLeaveAloneBody" : key + "Body";
        var body = new TextBlock { Text = Strings.Get(said), TextWrapping = TextWrapping.Wrap };
        if (!await Dialogs.Ask(root, Strings.Get(key), body, Strings.Get(key), destructive: true)) return;
        try
        {
            if (await LeaveOrHandOverAsync(root)) await Session.RefreshRoomsAsync();
        }
        catch (Exception error)
        {
            _context.ShowNotice(Strings.Failure(error));
        }
    }

    /// <summary>
    /// Leaves. In a group the core answers last_admin to the only admin, who then names who takes over: the core hands
    /// them an admin key the relay knows as the person leaves, so they act as admin once the person is gone. A
    /// successor whose card this device does not hold yet cannot take over yet: the person reads it and stays.
    /// </summary>
    private async Task<bool> LeaveOrHandOverAsync(XamlRoot root)
    {
        try
        {
            await Session.Client.LeaveRoom(_room.RoomId);
            return true;
        }
        catch (Exception error) when (IsGroup && Failures.Code(error) == Failures.LastAdmin)
        {
            if (await ChooseSuccessorAsync(root) is not { } successor) return false;
            try
            {
                await Session.Client.LeaveRoomHandingOver(_room.RoomId, successor.DeviceId);
                return true;
            }
            catch (Exception refused) when (Failures.Code(refused) == Failures.SuccessorNotReady)
            {
                _context.ShowNotice(Strings.Format("FailureSuccessorNotReady", successor.Name));
                return false;
            }
        }
    }

    /// <summary>The core keeps an admin in every room: the only admin chooses who takes over before leaving.</summary>
    private async Task<MemberInfo?> ChooseSuccessorAsync(XamlRoot root)
    {
        var successors = RoomRules.Successors(_room);
        var choice = new RadioButtons { SelectedIndex = 0 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(choice, "successor");
        foreach (var member in successors) choice.Items.Add(member.Name);
        if (successors.Count == 0)
        {
            // Nobody else is in the room to take over yet: say so, since leaving did not happen.
            _context.ShowNotice(Strings.Get("FailureLastAdminAlone"));
            return null;
        }
        // The question wraps over the dialog's width, which a header of the choice would not.
        var question = new TextBlock { Text = Strings.Get("RoomLeaveSuccessor"), TextWrapping = TextWrapping.Wrap };
        var body = new StackPanel { Spacing = 8, Children = { question, choice } };
        if (!await Dialogs.Ask(root, Strings.Get("RoomLeave"), body, Strings.Get("RoomLeaveHandOver"), destructive: true)) return null;
        return successors[Math.Max(0, choice.SelectedIndex)];
    }

    private static StackPanel Section(string key) => new()
    {
        Spacing = 6,
        Children = { new TextBlock { Text = Strings.Get(key), Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] } },
    };

    private Button Button(string key, Func<Task> action)
    {
        var button = new Button { Content = Strings.Get(key) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, key);
        button.Click += (_, _) => _context.Try(action);
        return button;
    }
}
