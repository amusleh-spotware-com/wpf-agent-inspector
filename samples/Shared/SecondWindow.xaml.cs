using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace WpfAgentInspector.Sample;

public partial class SecondWindow : Window
{
    public SecondWindow() => InitializeComponent();

    public static void OpenOnNewThread()
    {
        var thread = new Thread(Run) { IsBackground = true, Name = "Second UI thread" };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private static void Run()
    {
        var window = new SecondWindow();

        window.Closed += (sender, args) => Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
        window.Show();
        Dispatcher.Run();
    }
}
