using System.Collections.Concurrent;
using System.IO.Pipes;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Server.Sessions;

internal sealed class AgentClient : IAsyncDisposable
{
    private const int RequestCapacity = 256;

    private readonly NamedPipeClientStream pipe;
    private readonly SemaphoreSlim writeGate = new(1, 1);
    private readonly ConcurrentDictionary<uint, TaskCompletionSource<AgentReply>> pending = new();
    private readonly CancellationTokenSource closing = new();
    private readonly Task reading;
    private int nextId;

    private readonly int processId;

    private AgentClient(NamedPipeClientStream pipe, int processId)
    {
        this.pipe = pipe;
        this.processId = processId;
        reading = Task.Run(ReadLoopAsync);
    }

    public bool IsConnected => pipe.IsConnected && !reading.IsCompleted;

    public static async Task<AgentClient> ConnectAsync(int processId, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var pipe = new NamedPipeClientStream(".", ProtocolInfo.PipeName(processId), PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        try
        {
            await pipe.ConnectAsync(timeout, cancellationToken).ConfigureAwait(false);

            return new AgentClient(pipe, processId);
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);

            throw;
        }
    }

    public async Task<AgentReply> SendAsync(string command, IReadOnlyList<KeyValuePair<string, string>> arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (reading.IsCompleted)
            throw new IOException("the agent pipe is closed");

        var request = new AgentRequest((uint)Interlocked.Increment(ref nextId), command, arguments);
        var completion = new TaskCompletionSource<AgentReply>(TaskCreationOptions.RunContinuationsAsynchronously);

        pending[request.Id] = completion;

        try
        {
            return await ExchangeAsync(request, completion.Task, timeout, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            pending.TryRemove(request.Id, out _);
        }
    }

    private async Task<AgentReply> ExchangeAsync(AgentRequest request, Task<AgentReply> answer, TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            await WriteAsync(request.Encode(new WireWriter(RequestCapacity)), cancellationToken).ConfigureAwait(false);

            return await answer.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _ = StopAsync(request.Id);

            throw;
        }
        catch (TimeoutException exception)
        {
            _ = StopAsync(request.Id);

            throw new TimeoutException(string.Create(CultureInfo.InvariantCulture, $"the agent did not answer '{request.Command}' within {timeout.TotalSeconds:0} s"), exception);
        }
    }

    private async Task StopAsync(uint id)
    {
        try
        {
            await WriteAsync(new AgentRequest(id, ProtocolInfo.CancelCommand, []).Encode(new WireWriter(RequestCapacity)), closing.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException or InvalidOperationException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        await closing.CancelAsync().ConfigureAwait(false);
        await pipe.DisposeAsync().ConfigureAwait(false);
        await reading.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        closing.Dispose();
        writeGate.Dispose();
    }

    private async Task WriteAsync(ArraySegment<byte> frame, CancellationToken cancellationToken)
    {
        await writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await pipe.WriteAsync(frame.AsMemory(), cancellationToken).ConfigureAwait(false);
            await pipe.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            writeGate.Release();
        }
    }

    private async Task ReadLoopAsync()
    {
        var reader = new FrameReader(pipe);

        try
        {
            while (await reader.ReadAsync(closing.Token).ConfigureAwait(false) is { } frame)
                Complete(AgentReply.Decode(frame));
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException or InvalidDataException)
        {
        }
        finally
        {
            foreach (var waiting in pending.Values)
                waiting.TrySetException(ServerErrors.AgentLost(processId));
        }
    }

    private void Complete(AgentReply reply)
    {
        if (pending.TryGetValue(reply.Id, out var completion))
            completion.TrySetResult(reply);
    }
}
