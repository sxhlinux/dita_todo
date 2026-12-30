using Microsoft.UI.Xaml;
using TickTickLite.Services;

namespace TickTickLite;

public partial class App : Application
{
    public static Window? MainWindow { get; private set; }

    public App()
    {
        InitializeComponent();
        RequestedTheme = ApplicationTheme.Light;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        ReminderNotifier.Initialize();
        MainWindow = new MainWindow();
        MainWindow.Activate();
    }
}
