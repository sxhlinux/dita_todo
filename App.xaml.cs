using System.Threading;
using Microsoft.UI.Xaml;
using TickTickLite.Services;

namespace TickTickLite;

public partial class App : Application
{
    private const string InstanceMutexName = @"Local\TickTickLite.SingleInstance.Mutex";
    private const string ActivateEventName = @"Local\TickTickLite.SingleInstance.Activate";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _activateEvent;
    private Thread? _activationThread;

    public static Window? MainWindow { get; private set; }

    public App()
    {
        InitializeComponent();
        RequestedTheme = ApplicationTheme.Light;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _instanceMutex = new Mutex(initiallyOwned: true, InstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            _instanceMutex.Dispose();
            _instanceMutex = null;
            SignalExistingInstance();
            Exit();
            return;
        }

        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _activationThread = new Thread(ActivationLoop)
        {
            IsBackground = true,
            Name = "TickTickLite activation listener",
        };
        _activationThread.Start();

        ReminderNotifier.Initialize();
        MainWindow = new MainWindow();
        MainWindow.Activate();
    }

    private static void SignalExistingInstance()
    {
        try
        {
            using var existing = EventWaitHandle.OpenExisting(ActivateEventName);
            existing.Set();
        }
        catch
        {
            // The first instance may still be starting up.
        }
    }

    private void ActivationLoop()
    {
        var activateEvent = _activateEvent;
        if (activateEvent is null) return;
        while (true)
        {
            try
            {
                activateEvent.WaitOne();
                if (MainWindow is TickTickLite.MainWindow window)
                {
                    window.DispatcherQueue.TryEnqueue(() => window.BringToForeground());
                }
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch
            {
                // Keep listening for future activation requests.
            }
        }
    }
}
