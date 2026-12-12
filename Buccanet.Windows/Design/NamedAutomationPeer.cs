using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;

namespace Buccanet.Windows.Design;

/// <summary>
/// The automation peer of a composed control such as a message or a room row: a UserControl has none of its own,
/// so screen readers and UI Automation would skip its name and reach only its parts.
/// </summary>
public sealed partial class NamedAutomationPeer(FrameworkElement owner, AutomationControlType type) : FrameworkElementAutomationPeer(owner)
{
    protected override AutomationControlType GetAutomationControlTypeCore() => type;

    protected override string GetClassNameCore() => Owner.GetType().Name;
}
