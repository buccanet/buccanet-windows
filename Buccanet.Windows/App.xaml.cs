using Buccanet.Windows.Features.Notifications;
using Buccanet.Windows.Features.Shell;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Microsoft.Windows.AppNotifications;

namespace Buccanet.Windows;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        LaunchOptions.ApplyLanguage();
        if (LaunchOptions.Theme is { } theme) RequestedTheme = theme;
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Toasts.Register();
        var activated = AppInstance.GetCurrent().GetActivatedEventArgs();
        if (activated.Kind == ExtendedActivationKind.AppNotification && activated.Data is AppNotificationActivatedEventArgs notification)
        {
            Toasts.Launched(notification);
        }
        _window = new MainWindow();
        _window.Activate();
    }
}
