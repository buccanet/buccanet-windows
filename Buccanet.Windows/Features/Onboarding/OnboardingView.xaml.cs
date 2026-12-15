using Buccanet.Windows.Features.Shell;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Buccanet.Windows.Features.Onboarding;

/// <summary>Creates this device: its keys are made on this computer and sealed for the Windows account.</summary>
public sealed partial class OnboardingView : UserControl
{
    private ShellContext? _context;

    public OnboardingView() => InitializeComponent();

    /// <summary>Raised once the device exists.</summary>
    public event Action? Created;

    public void Attach(ShellContext context) => _context = context;

    private async void OnStart(object sender, RoutedEventArgs e) => await StartAsync();

    private async void OnNameKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != global::Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        await StartAsync();
    }

    private async Task StartAsync()
    {
        if (_context is null || string.IsNullOrWhiteSpace(NameBox.Text) || !StartButton.IsEnabled) return;
        Busy(true);
        try
        {
            await _context.Session.CreateDeviceAsync(NameBox.Text.Trim());
            Busy(false);
            Created?.Invoke();
        }
        catch (Exception error)
        {
            _context.ShowNotice(Strings.Failure(error));
            Busy(false);
        }
    }

    private void Busy(bool busy)
    {
        Core.TraceLog.Write($"busy: onboarding {(busy ? "on" : "off")}");
        StartButton.IsEnabled = !busy;
        StartLabel.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
        StartProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        StartProgress.IsActive = busy;
    }
}
