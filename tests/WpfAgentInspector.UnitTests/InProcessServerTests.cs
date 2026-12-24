using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using WpfAgentInspector.Server;

namespace WpfAgentInspector.UnitTests;

public sealed class InProcessServerTests
{
    private static readonly TimeSpan WellWithinTheExitGrace = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Call_WithAnUnknownArgument_IsRefusedByTheArgumentFilter()
    {
        var result = await CallAsync("get_tree", new(StringComparer.Ordinal) { ["bogus"] = 1 });

        Assert.True(result.IsError);
        Assert.StartsWith("ERROR InvalidArgument: get_tree takes no argument 'bogus' - it takes app, element", Text(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Call_ForAProcessThatIsNotRunning_AnswersTheToolBoundaryError()
    {
        var result = await CallAsync("get_tree", new(StringComparer.Ordinal) { ["app"] = "2147483646" });

        Assert.Equal("ERROR AttachFailed: pid 2147483646 is not running\nremedy: call list_apps for the running WPF apps", Text(result));
    }

    [Fact]
    public async Task Call_ToAToolThatDoesNotExist_FailsWithTheServersMessage()
    {
        var failure = await Assert.ThrowsAsync<ModelContextProtocol.McpProtocolException>(static () => CallAsync("no_such_tool", []));

        Assert.Equal("Request failed (remote): Unknown tool: 'no_such_tool'", failure.Message);
    }

    [Fact]
    public async Task Dispose_WithoutAClient_EndsTheServerBeforeItsExitGrace()
    {
        var server = new InProcessServer();
        var failure = await Record.ExceptionAsync(() => server.DisposeAsync().AsTask().WaitAsync(WellWithinTheExitGrace, TestContext.Current.CancellationToken));

        Assert.Null(failure);
    }

    private static async Task<CallToolResult> CallAsync(string tool, Dictionary<string, object?> arguments)
    {
        await using var server = new InProcessServer();
        await using var client = await McpClient.CreateAsync(server.ClientTransport(), cancellationToken: TestContext.Current.CancellationToken);

        return await client.CallToolAsync(tool, arguments, cancellationToken: TestContext.Current.CancellationToken);
    }

    private static string Text(CallToolResult result) => Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
}
