using System.IO;
using System.IO.Pipes;
using WpfAgentInspector.Protocol;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.UnitTests;

public sealed class AgentClientTests
{
    private const string Wait = "wait_for";

    [Fact]
    public async Task SendAsync_ACancelledCall_NamesItsIdToTheAgent_AndALateAnswerIsNotTheNextCallsAnswer()
    {
        await using var agent = new FakeAgent();
        await using var client = await agent.ConnectAsync();
        using var call = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var waiting = client.SendAsync(Wait, [], FakeAgent.Patience, call.Token);
        var request = await agent.NextAsync();

        await call.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);

        var stop = await agent.NextAsync();

        await agent.AnswerAsync(new AgentReply(request.Id, false, "ERROR UnknownCommand: late", null));

        var next = client.SendAsync("hello", [], FakeAgent.Patience, TestContext.Current.CancellationToken);
        var asked = await agent.NextAsync();

        await agent.AnswerAsync(new AgentReply(asked.Id, true, "hello back", null));

        Assert.Equal(Wait, request.Command);
        Assert.Equal("cancel_request", stop.Command);
        Assert.Equal(request.Id, stop.Id);
        Assert.Empty(stop.Arguments);
        Assert.Equal("hello back", (await next).Text);
    }

    [Fact]
    public async Task SendAsync_ACallWhoseDeadlinePassed_NamesItsIdToTheAgentToo()
    {
        await using var agent = new FakeAgent();
        await using var client = await agent.ConnectAsync();
        var waiting = client.SendAsync(Wait, [], TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        var request = await agent.NextAsync();
        var failure = await Assert.ThrowsAsync<TimeoutException>(() => waiting);
        var stop = await agent.NextAsync();

        Assert.Equal("the agent did not answer 'wait_for' within 1 s", failure.Message);
        Assert.Equal("cancel_request", stop.Command);
        Assert.Equal(request.Id, stop.Id);
    }

    private sealed class FakeAgent : IAsyncDisposable
    {
        public static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

        private static readonly int NoProcess = -Environment.ProcessId;

        private readonly NamedPipeServerStream pipe = new(ProtocolInfo.PipeName(NoProcess), PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        private readonly FrameReader reader;

        public FakeAgent() => reader = new FrameReader(pipe);

        public async Task<AgentClient> ConnectAsync()
        {
            var connected = pipe.WaitForConnectionAsync(TestContext.Current.CancellationToken);
            var client = await AgentClient.ConnectAsync(NoProcess, Patience, TestContext.Current.CancellationToken);

            await connected;

            return client;
        }

        public async Task<AgentRequest> NextAsync() =>
            AgentRequest.Decode(await reader.ReadAsync(TestContext.Current.CancellationToken).WaitAsync(Patience, TestContext.Current.CancellationToken) ?? throw new InvalidDataException("the client closed the pipe"));

        public async Task AnswerAsync(AgentReply reply) =>
            await pipe.WriteAsync(reply.Encode(new WireWriter(64)).AsMemory(), TestContext.Current.CancellationToken);

        public ValueTask DisposeAsync() => pipe.DisposeAsync();
    }
}
