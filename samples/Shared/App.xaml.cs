using System.Linq;
using System.Windows;

namespace WpfAgentInspector.Sample;

public partial class App : Application
{
    private static readonly System.Collections.Generic.Dictionary<string, System.Action> StartupModes = new(System.StringComparer.Ordinal)
    {
        ["--fail-startup"] = FailStartupBeforeTheFirstWindow,
        ["--relaunch"] = RelaunchAtOnce,
        ["--relaunch-linger"] = RelaunchAndLinger,
        ["--relaunch-late"] = RelaunchThroughAHelperAfterExiting,
        ["--relaunch-late-logged"] = LogThenRelaunchThroughAHelper,
    };

    protected override void OnStartup(StartupEventArgs e)
    {
        foreach (var mode in StartupModes.Where(mode => e.Args.Contains(mode.Key)))
            mode.Value();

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

    private static void RelaunchAtOnce() => RelaunchAsANewProcess(System.TimeSpan.Zero);

    private static void RelaunchAndLinger() => RelaunchAsANewProcess(System.TimeSpan.FromSeconds(40));

    private static void LogThenRelaunchThroughAHelper()
    {
        System.Console.Out.WriteLine("restarting to apply the update");
        System.Console.Out.Flush();
        RelaunchThroughAHelper(exitCode: 0);
    }

    private static void RelaunchThroughAHelperAfterExiting() => RelaunchThroughAHelper(exitCode: 1);

    private static void RelaunchThroughAHelper(int exitCode)
    {
#if NET
        var self = System.Environment.ProcessPath!;
#else
        var self = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
#endif
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd", "/d /c ping -n 3 127.0.0.1 >nul & start \"\" \"" + self + "\"") { UseShellExecute = false, CreateNoWindow = true });
        System.Environment.Exit(exitCode);
    }

    private static void RelaunchAsANewProcess(System.TimeSpan linger)
    {
#if NET
        System.Diagnostics.Process.Start(System.Environment.ProcessPath!);
#else
        System.Diagnostics.Process.Start(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName);
#endif
        System.Threading.Thread.Sleep(linger);
        System.Environment.Exit(1);
    }
}
