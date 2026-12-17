using System.Linq;
using System.Windows;

namespace WpfAgentInspector.Sample;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Contains("--fail-startup"))
            FailStartupBeforeTheFirstWindow();

        if (e.Args.Contains("--relaunch"))
            RelaunchAsANewProcess();

        base.OnStartup(e);

        DispatcherUnhandledException += (_, failure) => failure.Handled = failure.Exception is System.InvalidOperationException { Message: WpfAgentInspector.Sample.MainWindow.SimulatedFailure };

        if (e.Args.Contains("--second"))
            Dispatcher.BeginInvoke(new System.Action(SecondWindow.OpenOnNewThread));
    }

    private static void FailStartupBeforeTheFirstWindow()
    {
        System.Threading.Thread.Sleep(1500);
        System.Console.Error.WriteLine("simulated startup failure: the sample was started with --fail-startup");
        System.Environment.Exit(3);
    }

    private static void RelaunchAsANewProcess()
    {
#if NET
        System.Diagnostics.Process.Start(System.Environment.ProcessPath!);
#else
        System.Diagnostics.Process.Start(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName);
#endif
        System.Environment.Exit(1);
    }
}
