using System.Windows.Threading;

namespace WpfAgentInspector.Agent.Hosting;

internal static class Ui
{
    public static TimeSpan Deadline { get; set; } = TimeSpan.FromSeconds(10);

    public static Task<T> RunAsync<T>(Dispatcher? dispatcher, Func<T> work, CancellationToken cancellationToken) =>
        RunAsync(dispatcher, work, DispatcherPriority.Send, cancellationToken);

    public static Task<T> OnAsync<T>(object target, Func<T> work, CancellationToken cancellationToken) =>
        RunAsync((target as DispatcherObject)?.Dispatcher, work, DispatcherPriority.Send, cancellationToken);

    public static async Task<T> RunAsync<T>(Dispatcher? dispatcher, Func<T> work, DispatcherPriority priority, CancellationToken cancellationToken)
    {
        if (dispatcher is null || (dispatcher.CheckAccess() && priority is DispatcherPriority.Send))
            return work();

        if (dispatcher.HasShutdownStarted)
            throw AgentErrors.DispatcherGone();

        var operation = dispatcher.InvokeAsync(work, priority, cancellationToken);

        try
        {
            return await Deadlines.WithinAsync(operation.Task, Deadline, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            operation.Abort();

            throw;
        }
    }

    public static Task<bool> SettleAsync(Dispatcher? dispatcher, CancellationToken cancellationToken) =>
        RunAsync(dispatcher, static () => true, DispatcherPriority.ContextIdle, cancellationToken);

    public static async Task<bool> SettleAfterAsync(Dispatcher? dispatcher, TimeSpan delay, CancellationToken cancellationToken)
    {
        if (delay > TimeSpan.Zero)
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);

        return await SettleAsync(dispatcher, cancellationToken).ConfigureAwait(false);
    }
}
