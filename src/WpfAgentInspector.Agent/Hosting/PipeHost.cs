using System.IO.Pipes;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Agent.Hosting;

internal sealed class PipeHost : IDisposable
{
    private const int ReplyCapacity = 1024;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(250);

    private readonly string pipeName;
    private readonly CommandRouter router;
    private readonly CancellationTokenSource stopping = new();

    private PipeHost(string pipeName, CommandRouter router)
    {
        this.pipeName = pipeName;
        this.router = router;
    }

    public static PipeHost Start(string pipeName, CommandRouter router)
    {
        var host = new PipeHost(pipeName, router);

        _ = Task.Run(host.AcceptLoopAsync);

        return host;
    }

    public void Stop() => stopping.Cancel();

    public void Dispose() => stopping.Dispose();

    private async Task AcceptLoopAsync()
    {
        while (!stopping.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;

            try
            {
                pipe = Create();
                await pipe.WaitForConnectionAsync(stopping.Token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException or UnauthorizedAccessException)
            {
                pipe?.Dispose();

                if (stopping.IsCancellationRequested || !await BackOffAsync().ConfigureAwait(false))
                    return;

                continue;
            }

            _ = Task.Run(() => ServeAsync(pipe));
        }
    }

    private async Task<bool> BackOffAsync()
    {
        try
        {
            await Task.Delay(RetryDelay, stopping.Token).ConfigureAwait(false);

            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private NamedPipeServerStream Create()
    {
#if NET
        return new NamedPipeServerStream(pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
#else
        var security = new PipeSecurity();

        security.AddAccessRule(new PipeAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));

        return new NamedPipeServerStream(pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
#endif
    }

    private async Task ServeAsync(NamedPipeServerStream pipe)
    {
        using var writeGate = new SemaphoreSlim(1, 1);
        using var running = new RunningRequests(router, stopping.Token);
        var pending = new List<Task>();

        try
        {
            await ReadLoopAsync(pipe, writeGate, running, pending).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidDataException or OperationCanceledException)
        {
        }
        finally
        {
            running.Disconnect();
            await Task.WhenAll(Snapshot(pending)).ConfigureAwait(false);
            pipe.Dispose();
        }
    }

    private async Task ReadLoopAsync(NamedPipeServerStream pipe, SemaphoreSlim writeGate, RunningRequests running, List<Task> pending)
    {
        var reader = new FrameReader(pipe);

        while (await reader.ReadAsync(stopping.Token).ConfigureAwait(false) is { } frame)
        {
            var request = AgentRequest.Decode(frame);

            if (request.Command is ProtocolInfo.CancelCommand)
            {
                running.Cancel(request.Id);

                continue;
            }

            var reply = RespondAsync(pipe, writeGate, running.RunAsync(request));

            lock (pending)
            {
                pending.RemoveAll(static task => task.IsCompleted);
                pending.Add(reply);
            }
        }
    }

    private static async Task RespondAsync(NamedPipeServerStream pipe, SemaphoreSlim writeGate, Task<AgentReply> answer)
    {
        var reply = await answer.ConfigureAwait(false);
        var head = reply.EncodeHead(new WireWriter(ReplyCapacity + Encoding.UTF8.GetByteCount(reply.Text)));

        await writeGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);

        try
        {
            await WriteAsync(pipe, head, reply.Binary).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
        }
        finally
        {
            writeGate.Release();
        }
    }

    private static async Task WriteAsync(Stream pipe, ArraySegment<byte> head, byte[]? binary)
    {
#if NET
        await pipe.WriteAsync(head.AsMemory(), CancellationToken.None).ConfigureAwait(false);

        if (binary is { Length: > 0 })
            await pipe.WriteAsync(binary.AsMemory(), CancellationToken.None).ConfigureAwait(false);
#else
        await pipe.WriteAsync(head.Array!, head.Offset, head.Count, CancellationToken.None).ConfigureAwait(false);

        if (binary is { Length: > 0 })
            await pipe.WriteAsync(binary, 0, binary.Length, CancellationToken.None).ConfigureAwait(false);
#endif
        await pipe.FlushAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private static Task[] Snapshot(List<Task> pending)
    {
        lock (pending)
            return [.. pending];
    }
}
