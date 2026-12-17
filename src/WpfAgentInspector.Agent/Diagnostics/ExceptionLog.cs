using System.Windows;
using System.Windows.Threading;

namespace WpfAgentInspector.Agent.Diagnostics;

internal static class ExceptionLog
{
    public const string Prefix = "Exception ";

#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif
    private static readonly List<Dispatcher> Watched = [];

    public static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += OnDomainException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTask;
        Watch(Application.Current?.Dispatcher);
    }

    public static void Uninstall()
    {
        AppDomain.CurrentDomain.UnhandledException -= OnDomainException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTask;

        lock (Gate)
        {
            foreach (var dispatcher in Watched)
                dispatcher.UnhandledException -= OnDispatcherException;

            Watched.Clear();
        }
    }

    public static void Watch(Dispatcher? dispatcher)
    {
        if (dispatcher is null)
            return;

        lock (Gate)
        {
            if (Watched.Contains(dispatcher))
                return;

            Watched.Add(dispatcher);
        }

        dispatcher.UnhandledException += OnDispatcherException;
    }

    public static string Describe(Exception exception)
    {
        var frame = exception.StackTrace?.Split('\n').Select(static line => line.Trim()).FirstOrDefault(static line => line.Length > 0);

        return exception.GetType().FullName + ": " + exception.Message.Replace('\r', ' ').Replace('\n', ' ') + (frame is null ? string.Empty : " | " + frame);
    }

    private static void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs arguments) =>
        Record("on UI thread " + ((Dispatcher)sender).Thread.ManagedThreadId.ToString(CultureInfo.InvariantCulture), arguments.Exception);

    private static void OnDomainException(object sender, UnhandledExceptionEventArgs arguments) =>
        Record(arguments.IsTerminating ? "unhandled, terminating the process" : "unhandled on a background thread", arguments.ExceptionObject as Exception);

    private static void OnUnobservedTask(object? sender, UnobservedTaskExceptionEventArgs arguments) =>
        Record("in an unobserved task", arguments.Exception);

    private static void Record(string where, Exception? exception)
    {
        if (exception is not null)
            TraceLog.Add(Prefix + where + ": " + Describe(exception));
    }
}
