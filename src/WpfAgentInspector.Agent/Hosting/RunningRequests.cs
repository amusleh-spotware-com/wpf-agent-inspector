using System.Collections.Concurrent;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Agent.Hosting;

internal sealed class RunningRequests(CommandRouter router, CancellationToken stopping) : IDisposable
{
    private readonly ConcurrentDictionary<uint, CancellationTokenSource> watching = new();
    private readonly CancellationTokenSource connection = CancellationTokenSource.CreateLinkedTokenSource(stopping);

    public Task<AgentReply> RunAsync(AgentRequest request) =>
        request.Command is "wait_for" or "ui_health" ? WatchAsync(request) : router.DispatchAsync(request, stopping);

    public void Cancel(uint id)
    {
        if (!watching.TryGetValue(id, out var source))
            return;

        try
        {
            source.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void Disconnect() => connection.Cancel();

    public void Dispose() => connection.Dispose();

    private async Task<AgentReply> WatchAsync(AgentRequest request)
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(connection.Token);

        watching[request.Id] = source;

        try
        {
            return await router.DispatchAsync(request, source.Token).ConfigureAwait(false);
        }
        finally
        {
            watching.TryRemove(request.Id, out _);
        }
    }
}
