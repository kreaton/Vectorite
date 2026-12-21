using System.Windows;
using System.Windows.Threading;

namespace Vectorite;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnError;
        var window = new MainWindow();
        window.Show();
        if (e.Args.Length > 0) window.OpenFile(e.Args[0]);
    }

    private void OnError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(e.Exception.Message, "Vectorite", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
