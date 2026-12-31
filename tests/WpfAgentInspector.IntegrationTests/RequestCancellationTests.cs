using System.Globalization;
using System.IO;
using System.IO.Pipes;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class RequestCancellationTests(WpfHost host)
{
    private const string Wait = "wait_for";

    [Fact]
    public async Task WaitFor_CancelledByItsId_AnswersCancelled_AndTheConnectionServesTheNextRequest()
    {
        await using var agent = new PipedAgent(CommandRouter.Create());

        await agent.ConnectAsync();
        await agent.SendAsync(7, Wait, new("element", "#NoSuchThing"), new("timeoutMs", "300000"));
        await agent.SendAsync(7, ProtocolInfo.CancelCommand);

        var cancelled = await agent.ReplyAsync();

        await agent.SendAsync(7, ProtocolInfo.CancelCommand);
        await agent.SendAsync(99, ProtocolInfo.CancelCommand);
        await agent.SendAsync(8, Wait, new KeyValuePair<string, string>("element", "#SaveButton"));

        var next = await agent.ReplyAsync();

        Assert.Equal(7u, cancelled.Id);
        Assert.False(cancelled.Succeeded);
        Assert.StartsWith("ERROR Cancelled: the request was cancelled", cancelled.Text, StringComparison.Ordinal);
        Assert.Equal(8u, next.Id);
        Assert.StartsWith("satisfied after ", next.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_WithAnAlreadyCancelledToken_IsCancelled_NotANullReference()
    {
        using var cancelled = new CancellationTokenSource();

        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Ui.RunAsync(host.Dispatcher, static () => true, cancelled.Token));
    }

    [Theory]
    [InlineData(Wait)]
    [InlineData("ui_health")]
    public async Task AWatchingRequest_IsCancelled_WhenItsConnectionCloses(string command)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var router = new CommandRouter();

        router.Add(command, async (_, cancellationToken) =>
        {
            await using var registration = cancellationToken.Register(() => stopped.TrySetResult());

            started.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);

            return CommandResult.Of("never");
        });

        await using var agent = new PipedAgent(router);

        await agent.ConnectAsync();
        await agent.SendAsync(1, command);
        await started.Task.WaitAsync(PipedAgent.Patience, TestContext.Current.CancellationToken);

        Assert.False(stopped.Task.IsCompleted);

        await agent.DisconnectAsync();
        await stopped.Task.WaitAsync(PipedAgent.Patience, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AnAction_StillFinishes_WhenItsConnectionCloses()
    {
        var acting = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var router = new CommandRouter();

        router.Add("interact", async (_, cancellationToken) =>
        {
            acting.SetResult(cancellationToken);
            await finish.Task;

            return CommandResult.Of("done");
        });
        router.Add(Wait, async (_, cancellationToken) =>
        {
            await using var registration = cancellationToken.Register(() => closed.TrySetResult());

            await Task.Delay(Timeout.Infinite, cancellationToken);

            return CommandResult.Of("never");
        });

        await using var agent = new PipedAgent(router);

        await agent.ConnectAsync();
        await agent.SendAsync(1, Wait);
        await agent.SendAsync(2, "interact");

        var token = await acting.Task.WaitAsync(PipedAgent.Patience, TestContext.Current.CancellationToken);

        await agent.DisconnectAsync();
        await closed.Task.WaitAsync(PipedAgent.Patience, TestContext.Current.CancellationToken);

        Assert.False(token.IsCancellationRequested);

        finish.SetResult();
    }

    [Fact]
    public async Task AnAction_CancelledByItsId_StillFinishes()
    {
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var router = new CommandRouter();

        router.Add("interact", async (_, cancellationToken) =>
        {
            await finish.Task;

            return CommandResult.Of(cancellationToken.IsCancellationRequested ? "stopped half-way" : "done");
        });
        router.Add("hello", static (_, _) => Task.FromResult(CommandResult.Of("hello")));

        await using var agent = new PipedAgent(router);

        await agent.ConnectAsync();
        await agent.SendAsync(1, "interact");
        await agent.SendAsync(1, ProtocolInfo.CancelCommand);
        await agent.SendAsync(2, "hello");

        var hello = await agent.ReplyAsync();

        finish.SetResult();

        var action = await agent.ReplyAsync();

        Assert.Equal(2u, hello.Id);
        Assert.Equal(1u, action.Id);
        Assert.Equal("done", action.Text);
    }

    private sealed class PipedAgent : IAsyncDisposable
    {
        public static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

        private readonly PipeHost host;
        private readonly NamedPipeClientStream pipe;
        private readonly FrameReader reader;

        public PipedAgent(CommandRouter router)
        {
            var name = "wpf-agent-inspector-test-" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + "-" + TestContext.Current.Test?.UniqueID;

            host = PipeHost.Start(name, router);
            pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            reader = new FrameReader(pipe);
        }

        public Task ConnectAsync() => pipe.ConnectAsync(Patience, TestContext.Current.CancellationToken);

        public async Task SendAsync(uint id, string command, params KeyValuePair<string, string>[] arguments) =>
            await pipe.WriteAsync(new AgentRequest(id, command, arguments).Encode(new WireWriter(64)).AsMemory(), TestContext.Current.CancellationToken);

        public async Task<AgentReply> ReplyAsync() =>
            AgentReply.Decode(await reader.ReadAsync(TestContext.Current.CancellationToken).WaitAsync(Patience, TestContext.Current.CancellationToken) ?? throw new InvalidDataException("the agent closed the pipe"));

        public ValueTask DisconnectAsync() => pipe.DisposeAsync();

        public async ValueTask DisposeAsync()
        {
            await pipe.DisposeAsync();
            host.Stop();
            host.Dispose();
        }
    }
}
