using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Ensign;

public partial class App : Application
{
    private const string MutexName = @"Local\Ensign_SingleInstance_Mutex";
    private const string ActivateEventName = @"Local\Ensign_Activate_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _activateEvent;
    private CancellationTokenSource? _listenCts;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instanceMutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            if (EventWaitHandle.TryOpenExisting(ActivateEventName, out var existingEvent))
            {
                using (existingEvent)
                {
                    existingEvent.Set();
                }
            }

            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown();
            return;
        }

        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _listenCts = new CancellationTokenSource();
        StartActivationListener(_listenCts.Token);

        base.OnStartup(e);

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        _ = mainWindow.InitializeBackgroundAsync();
    }

    private void StartActivationListener(CancellationToken token)
    {
        Task.Run(() =>
        {
            var handles = new[] { _activateEvent!, token.WaitHandle };
            while (!token.IsCancellationRequested)
            {
                int signaled = WaitHandle.WaitAny(handles);
                if (signaled != 0)
                    break;

                Dispatcher.InvokeAsync(() =>
                {
                    if (MainWindow is MainWindow main)
                    {
                        main.ShowFromTray();
                    }
                });
            }
        }, token);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _listenCts?.Cancel();
        _listenCts?.Dispose();
        _activateEvent?.Dispose();

        if (_instanceMutex is not null)
        {
            try { _instanceMutex.ReleaseMutex(); } catch { }
            _instanceMutex.Dispose();
        }

        base.OnExit(e);
    }
}
