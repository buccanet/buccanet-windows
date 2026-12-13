using Buccanet.Sdk;
using Buccanet.Windows.Core;
using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Features.Rooms;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Buccanet.Windows.Features.Actions;

/// <summary>Chooses the rooms to forward to, with search and several choices at once; returns their ids.</summary>
public static class ForwardDialog
{
    public static async Task<string[]> ChooseAsync(Session session, XamlRoot root, int count)
    {
        var rooms = session.Rooms.All.Where(room => !room.Devices && room.MayWrite).ToList();
        var names = rooms.ToDictionary(room => room.RoomId, room => RoomNames.Of(room));
        var search = new TextBox { PlaceholderText = Strings.Get("ForwardSearch") };
        var list = new ListView { SelectionMode = ListViewSelectionMode.Multiple, MaxHeight = 360 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(list, "forward-rooms");
        var chosen = new HashSet<string>();
        void Fill()
        {
            var shown = rooms.Where(room => Matches(names[room.RoomId], search.Text)).ToList();
            list.SelectionChanged -= OnSelection;
            list.Items.Clear();
            foreach (var room in shown) list.Items.Add(new ListViewItem { Content = names[room.RoomId], Tag = room.RoomId });
            foreach (var item in list.Items.Cast<ListViewItem>().Where(item => chosen.Contains((string)item.Tag))) list.SelectedItems.Add(item);
            list.SelectionChanged += OnSelection;
        }
        void OnSelection(object sender, SelectionChangedEventArgs e)
        {
            foreach (var added in e.AddedItems.Cast<ListViewItem>()) chosen.Add((string)added.Tag);
            foreach (var removed in e.RemovedItems.Cast<ListViewItem>()) chosen.Remove((string)removed.Tag);
        }
        search.TextChanged += (_, _) => Fill();
        Fill();
        var title = count == 1 ? Strings.Get("ForwardTitle") : Strings.Format("ForwardTitleMany", count);
        var body = new StackPanel { Spacing = 8, Width = 380, Children = { search, list } };
        return await Dialogs.Ask(root, title, body, Strings.Get("ForwardSend")) ? chosen.ToArray() : [];
    }

    private static bool Matches(string name, string query) =>
        query.Trim().Length == 0 || name.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase);
}
