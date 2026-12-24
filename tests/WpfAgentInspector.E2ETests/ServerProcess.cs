using System.ComponentModel;
using System.Diagnostics;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace WpfAgentInspector.E2ETests;

public sealed class ServerProcess : IAsyncDisposable
{
    private const int ShutdownMilliseconds = 10_000;

    private readonly Process process;

    private ServerProcess(Process process, McpClient client)
    {
        this.process = process;
        Client = client;
    }

    public McpClient Client { get; }

    public int ProcessId => process.Id;

    public static async Task<ServerProcess> StartAsync(IReadOnlyDictionary<string, string> environment, CancellationToken cancellationToken)
    {
        Assert.Contains("CLAUDE_CONFIG_DIR", environment);

        var process = Process.Start(StartInfo(environment)) ?? throw new InvalidOperationException("the server did not start");

        try
        {
            var transport = new StreamClientTransport(process.StandardInput.BaseStream, process.StandardOutput.BaseStream);

            return new ServerProcess(process, await McpClient.CreateAsync(transport, cancellationToken: cancellationToken));
        }
        catch
        {
            Kill(process);

            throw;
        }
    }

    public static Dictionary<string, string> IsolatedEnvironment() => new(StringComparer.Ordinal)
    {
        ["WPF_AGENT_INSPECTOR_UPDATE"] = "0",
        ["WPF_AGENT_INSPECTOR_HOME"] = Repository.IsolatedDirectory("home"),
        ["CLAUDE_CONFIG_DIR"] = Repository.IsolatedDirectory("claude"),
    };

    public async Task<CallToolResult> CallRawAsync(string tool, Dictionary<string, object?> arguments, CancellationToken cancellationToken) =>
        await Client.CallToolAsync(tool, arguments, cancellationToken: cancellationToken);

    public async Task<string> CallAsync(string tool, Dictionary<string, object?> arguments, CancellationToken cancellationToken) =>
        string.Join("\n", (await CallRawAsync(tool, arguments, cancellationToken)).Content.OfType<TextContentBlock>().Select(static block => block.Text));

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();
        Kill(process);
    }

    private static ProcessStartInfo StartInfo(IReadOnlyDictionary<string, string> environment)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, WorkingDirectory = Repository.Root };

        start.ArgumentList.Add(Repository.Server);
        start.ArgumentList.Add("serve");

        foreach (var (name, value) in environment)
            start.Environment[name] = value;

        return start;
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(ShutdownMilliseconds);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or NotSupportedException)
        {
        }

        process.Dispose();
    }
}
