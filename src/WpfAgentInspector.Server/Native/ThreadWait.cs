using Microsoft.Win32.SafeHandles;

namespace WpfAgentInspector.Server.Native;

internal static class ThreadWait
{
    public static async Task<bool> ExitedAsync(SafeWaitHandle thread, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var waitable = new ThreadHandle(thread);
        var signalled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var registration = ThreadPool.RegisterWaitForSingleObject(waitable, static (state, timedOut) => ((TaskCompletionSource<bool>)state!).TrySetResult(!timedOut), signalled, timeout, executeOnlyOnce: true);

        try
        {
            return await signalled.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            registration.Unregister(null);
        }
    }

    private sealed class ThreadHandle : WaitHandle
    {
        public ThreadHandle(SafeWaitHandle thread) => SafeWaitHandle = new SafeWaitHandle(thread.DangerousGetHandle(), ownsHandle: false);
    }
}
