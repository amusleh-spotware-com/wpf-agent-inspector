namespace WpfAgentInspector.Agent.Hosting;

internal static class Deadlines
{
    public static async Task<T> WithinAsync<T>(Task<T> task, TimeSpan timeout, CancellationToken cancellationToken)
    {
#if NET
        return await task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
#else
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var expired = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        deadline.CancelAfter(timeout);

        using (deadline.Token.Register(static state => ((TaskCompletionSource<bool>)state!).TrySetResult(true), expired))
        {
            if (await Task.WhenAny(new Task[] { task, expired.Task }).ConfigureAwait(false) != task)
                throw cancellationToken.IsCancellationRequested ? new OperationCanceledException(cancellationToken) : new TimeoutException();
        }

        return await task.ConfigureAwait(false);
#endif
    }
}
