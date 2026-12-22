using System.Threading;
using System.Windows;

namespace Crosshair;

public partial class App : Application
{
    private const string MutexName = @"Local\CrosshairOverlay.SingleInstance";
    private Mutex? _instanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instanceMutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            _instanceMutex.Dispose();
            _instanceMutex = null;

            MessageBox.Show(
                "Crosshair уже запущен. Его значок находится в системном трее — дважды кликните по нему, чтобы открыть настройки.",
                "Crosshair",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_instanceMutex is not null)
        {
            try
            {
                _instanceMutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Мьютекс уже не принадлежал этому потоку — ничего страшного при выходе.
            }

            _instanceMutex.Dispose();
            _instanceMutex = null;
        }

        base.OnExit(e);
    }
}
