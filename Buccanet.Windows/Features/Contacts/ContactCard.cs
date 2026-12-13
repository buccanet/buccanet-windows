using Buccanet.Sdk;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Contacts;

/// <summary>A person shared in a room: the name, Add while the person is not a contact, and Message.</summary>
public sealed partial class ContactCard : StackPanel
{
    public ContactCard(ChatMessage message, SharedContact shared, ShellContext context, Action<string> openRoom)
    {
        Spacing = 8;
        MinWidth = 240;
        var picture = new PersonPicture { DisplayName = shared.Name, Width = 40, Height = 40 };
        var kind = Strings.Get(shared.Kind == DeviceKind.Agent ? "MemberAgent" : "MemberPerson");
        var name = Text(shared.Name, "BodyStrongTextBlockStyle");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(name, "contact-name");
        var who = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, Text(kind, "MetaTextStyle") } };
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { picture, who } });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var known = context.Session.Contacts.Any(contact => contact.PersonId == shared.PersonId);
        if (!known && !message.Own) actions.Children.Add(Action("ContactAdd", () => context.Try(() => context.Session.Client.AddSharedContact(message.RoomId, message.Id))));
        actions.Children.Add(Action("MemberMessage", () => context.Try(async () =>
        {
            var room = await context.Session.Client.OpenDirect(shared.PersonId);
            await context.Session.RefreshRoomsAsync();
            openRoom(room.RoomId);
        })));
        Children.Add(actions);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, Strings.Format("ContactCardName", shared.Name));
    }

    private static TextBlock Text(string text, string style) => new() { Text = text, Style = (Style)Application.Current.Resources[style] };

    private static Button Action(string key, Action run)
    {
        var button = new Button { Content = Strings.Get(key) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, key);
        button.Click += (_, _) => run();
        return button;
    }
}
