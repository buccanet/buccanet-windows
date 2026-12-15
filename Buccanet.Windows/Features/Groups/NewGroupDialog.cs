using Buccanet.Sdk;
using Buccanet.Windows.Features.Contacts;
using Buccanet.Windows.Features.Conversation;
using Buccanet.Windows.Features.Media;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Groups;

/// <summary>
/// A new group, step by step: the people first, shown at once while the contacts fill in; then the name,
/// description and photo; then the settings. <c>create_group</c> checks it all before the room exists.
/// </summary>
public sealed class NewGroupDialog
{
    private readonly ShellContext _context;
    private readonly ContentDialog _dialog;
    private readonly PeoplePicker _people = new(several: true);
    private readonly TextBox _title = new() { Header = Strings.Get("RoomName"), MaxLength = 100 };
    private readonly TextBox _description = new() { Header = Strings.Get("RoomDescription"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 1000 };
    private readonly PersonPicture _photoView = new() { Width = 72, Height = 72 };
    private readonly ToggleSwitch _approval = new() { Header = Strings.Get("ApproveJoins"), IsOn = true };
    private readonly ToggleSwitch _adminsOnly = new() { Header = Strings.Get("RoomAdminsWrite") };
    private readonly ToggleSwitch _history = new() { Header = Strings.Get("RoomShareHistory"), IsOn = true };
    private readonly RadioButtons _disappearing = new() { Header = Strings.Get("RoomDisappearing"), MaxColumns = 2 };
    private readonly UIElement _about;
    private readonly UIElement _settings;
    private byte[] _photo = [];
    private int _step;
    private RoomInfo? _created;

    private NewGroupDialog(ShellContext context, XamlRoot root)
    {
        _context = context;
        foreach (var secs in RoomRules.DisappearingChoices) _disappearing.Items.Add(SystemTexts.Disappearing(secs));
        _disappearing.SelectedIndex = 0;
        _dialog = new ContentDialog { CloseButtonText = Strings.Get("Cancel"), DefaultButton = ContentDialogButton.Primary, XamlRoot = root };
        _dialog.PrimaryButtonClick += OnNext;
        _dialog.SecondaryButtonClick += (_, args) =>
        {
            args.Cancel = true;
            Show(_step - 1);
        };
        _about = About();
        _settings = Settings();
        _title.TextChanged += (_, _) =>
        {
            _photoView.DisplayName = _title.Text;
            AllowNext();
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_title, "group-title");
    }

    public static async Task<RoomInfo?> ShowAsync(ShellContext context, XamlRoot root)
    {
        var steps = new NewGroupDialog(context, root);
        steps.Show(0);
        steps._dialog.Opened += (_, _) => steps._people.Load(context.Session);
        await steps._dialog.ShowAsync();
        return steps._created;
    }

    private void Show(int step)
    {
        _step = Math.Clamp(step, 0, 2);
        _dialog.Title = Strings.Format("NewGroupStep", _step + 1, Strings.Get(_step switch { 0 => "NewGroupPeople", 1 => "NewGroupAbout", _ => "NewGroupSettings" }));
        _dialog.Content = _step switch { 0 => _people.View, 1 => _about, _ => _settings };
        _dialog.PrimaryButtonText = Strings.Get(_step == 2 ? "Create" : "Next");
        _dialog.SecondaryButtonText = _step == 0 ? "" : Strings.Get("Back");
        AllowNext();
    }

    /// <summary>The name step needs a name before going on; the other steps always can.</summary>
    private void AllowNext() => _dialog.IsPrimaryButtonEnabled = _step != 1 || _title.Text.Trim().Length > 0;

    private StackPanel About()
    {
        var photo = new Button { Content = Strings.Get("RoomPhotoChange") };
        photo.Click += async (_, _) =>
        {
            if (await SquarePhotoPicker.PickAsync(_context) is not { } jpeg) return;
            _photo = jpeg;
            _photoView.ProfilePicture = await Design.Pictures.FromBytes(jpeg, 144);
        };
        return new StackPanel { Spacing = 12, Width = 380, Children = { _photoView, photo, _title, _description } };
    }

    private ScrollViewer Settings() =>
        new() { MaxHeight = 420, Content = new StackPanel { Spacing = 12, Width = 380, Children = { _approval, _adminsOnly, _disappearing, _history } } };

    private async void OnNext(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (_step < 2)
        {
            args.Cancel = true;
            Show(_step + 1);
            return;
        }
        var deferral = args.GetDeferral();
        Busy(true);
        try
        {
            _created = await _context.Session.Client.CreateGroup(Draft());
            await _context.Session.RefreshRoomsAsync();
        }
        catch (Exception error)
        {
            args.Cancel = true;
            _context.ShowNotice(Strings.Failure(error));
        }
        finally
        {
            Busy(false);
            deferral.Complete();
        }
    }

    /// <summary>While the group is made, its buttons wait, so a second press cannot make it twice.</summary>
    private void Busy(bool busy)
    {
        _dialog.IsPrimaryButtonEnabled = !busy;
        _dialog.IsSecondaryButtonEnabled = !busy;
        Core.TraceLog.Write($"busy: new group {(busy ? "on" : "off")}");
    }

    private GroupDraft Draft()
    {
        var policy = BuccanetFfiMethods.DefaultRoomPolicy() with { Approval = _approval.IsOn };
        var disappearing = RoomRules.DisappearingChoices[Math.Max(0, _disappearing.SelectedIndex)];
        var settings = SettingsEdits.Group(_adminsOnly.IsOn, disappearing, _history.IsOn);
        var description = _description.Text.Trim().Length == 0 ? null : _description.Text.Trim();
        return new GroupDraft(_title.Text.Trim(), description, _photo, policy, settings, _people.Chosen.ToArray());
    }
}
