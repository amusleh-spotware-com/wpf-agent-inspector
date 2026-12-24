using System.Windows.Threading;

namespace WpfAgentInspector.Agent.Inspection;

internal static class ImagingThread
{
    public static async Task<T> RunAsync<T>(Func<T> work, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => Complete(work, completion)) { IsBackground = true, Name = "wpf-agent-inspector imaging" };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return await completion.Task.ConfigureAwait(false);
    }

    private static void Complete<T>(Func<T> work, TaskCompletionSource<T> completion)
    {
        try
        {
            completion.SetResult(ThenShutDown(work));
        }
        catch (Exception exception)
        {
            completion.SetException(exception);
        }
    }

    private static T ThenShutDown<T>(Func<T> work)
    {
        try
        {
            return work();
        }
        finally
        {
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        }
    }
}
