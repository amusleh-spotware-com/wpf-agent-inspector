using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.IntegrationTests;

public sealed class InternalErrorTests
{
    [Fact]
    public async Task DispatchAsync_ACommandThatThrows_NamesTheCommandTheFrameAndTheArguments()
    {
        var router = new CommandRouter();

        router.Add("broken_command", static (_, _) => throw new InvalidOperationException("boom"));

        var reply = await router.DispatchAsync(new AgentRequest(7, "broken_command", [new("element", "e12"), new("name", "Text"), new("value", "hunter2")]), TestContext.Current.CancellationToken);

        Assert.False(reply.Succeeded);
        Assert.Equal(7u, reply.Id);
        Assert.StartsWith("ERROR Internal: broken_command failed: InvalidOperationException: boom at WpfAgentInspector.IntegrationTests.InternalErrorTests.", reply.Text, StringComparison.Ordinal);
        Assert.Contains(" (element=e12, name=Text, value=(7 chars))\nremedy: report it at ", reply.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", reply.Text, StringComparison.Ordinal);
    }
}
