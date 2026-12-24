using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using ModelContextProtocol.Client;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class RemoteE2ETests(AppsFixture apps) : IAsyncLifetime
{
    private const string Token = "e2e-remote-token";
    private const string TokenOption = "--token";
    private const string UrlOption = "--url";

    private readonly int port = FreePort();
    private Process? server;

    private string Endpoint => "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/mcp";

    public async ValueTask InitializeAsync()
    {
        var start = Dotnet(["serve", "--http", "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture), TokenOption, Token], ServerProcess.IsolatedEnvironment());

        server = Process.Start(start) ?? throw new InvalidOperationException("the HTTP server did not start");
        server.OutputDataReceived += static (_, _) => { };
        server.ErrorDataReceived += static (_, _) => { };
        server.BeginOutputReadLine();
        server.BeginErrorReadLine();
        await WaitForPortAsync(server, port);
    }

    public ValueTask DisposeAsync()
    {
        try
        {
            server?.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
        }

        server?.Dispose();

        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task HttpServer_WithTheToken_AdvertisesEveryToolAndDrivesTheSampleApp()
    {
        await using var client = await ConnectAsync(Token);
        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);
        var app = apps.Net11.ToString(CultureInfo.InvariantCulture);
        var tree = await client.CallToolAsync("get_tree", Args.Of(("app", app), ("element", "#ButtonRow")), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(CensusE2ETests.Exercised.Count, tools.Count);
        Assert.Contains("Button #SaveButton \"Save\"", Text(tree), StringComparison.Ordinal);
    }

    [Fact]
    public async Task HttpServer_WithAWrongToken_RefusesTheConnection()
    {
        var refused = await Assert.ThrowsAnyAsync<Exception>(async () => await ConnectAsync("wrong-token"));

        Assert.Contains("401", refused.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Call_WithUrlAndToken_AnswersFromTheRemoteServer()
    {
        var (exit, output) = await CliAsync(["call", "list_apps", .. Authorized], []);

        Assert.Equal(0, exit);
        Assert.Contains(apps.Net11.ToString(CultureInfo.InvariantCulture), output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Doctor_WithRemote_ChecksTheServerAndListsItsApps()
    {
        var (exit, output) = await CliAsync(["doctor", "--remote", Endpoint, TokenOption, Token], ServerProcess.IsolatedEnvironment());

        Assert.Equal(0, exit);
        Assert.Contains("remote " + Endpoint + ":", output, StringComparison.Ordinal);
        Assert.Contains(apps.Net11.ToString(CultureInfo.InvariantCulture) + " WpfAgentInspector.Sample.Net11", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bundle_WritesAToolWithItsOwnRuntimeThatRunsWithoutAnInstalledDotnet()
    {
        var folder = Repository.IsolatedDirectory("bundle");
        var (exit, output) = await CliAsync(["bundle", "--out", folder], []);
        var version = Process.Start(new ProcessStartInfo(Path.Combine(folder, "dotnet", "dotnet.exe"), [Path.Combine(folder, "tool", "wpf-agent-inspector.dll"), "--version"]) { RedirectStandardOutput = true, UseShellExecute = false, Environment = { ["DOTNET_ROOT"] = null, ["PATH"] = Environment.GetFolderPath(Environment.SpecialFolder.System) } })!;
        var printed = await version.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);

        await version.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, exit);
        Assert.Contains("with its own .NET ", output, StringComparison.Ordinal);
        Assert.Equal(0, version.ExitCode);
        Assert.Matches(@"^\d+\.\d+\.\d+", printed);
        Assert.True(File.Exists(Path.Combine(folder, "guest.cmd")));
    }

    [Fact]
    public async Task Call_ScreenshotWithSave_WritesTheRemotePngOnThisMachine()
    {
        var file = Path.Combine(Repository.IsolatedDirectory("shot"), "remote.png");
        var json = "{\"app\":\"" + apps.Net11.ToString(CultureInfo.InvariantCulture) + "\",\"element\":\"#ButtonRow\"}";
        var (exit, output) = await CliAsync(["call", "screenshot", .. Authorized, "--json", json, "--save", file], []);
        var bytes = await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);

        Assert.Equal(0, exit);
        Assert.Contains("saved " + file, output, StringComparison.Ordinal);
        Assert.Equal((byte[])[0x89, 0x50, 0x4E, 0x47], bytes[..4]);
    }

    [Fact]
    public async Task Call_WithUrlAndNoToken_AnswersRemoteUnavailableWithARemedy()
    {
        var (exit, output) = await CliAsync(["call", "list_apps", UrlOption, Endpoint], []);

        Assert.Equal(3, exit);
        Assert.Contains("ERROR RemoteUnavailable:", output, StringComparison.Ordinal);
        Assert.Contains("remedy:", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Guest_DryRun_PlansAConsoleSessionTaskAFirewallRuleAndPrintsTheHostCommand()
    {
        var environment = ServerProcess.IsolatedEnvironment();
        var (exit, output) = await CliAsync(["guest", "--dry-run", "--port", "5599"], environment);
        var tokenFile = Path.Combine(environment["WPF_AGENT_INSPECTOR_HOME"], ".wpf-agent-inspector", "remote.token");
        var token = (await File.ReadAllTextAsync(tokenFile, TestContext.Current.CancellationToken)).Trim();

        Assert.Equal(0, exit);
        Assert.Matches(@"planned: schtasks /Create /F /TN WpfAgentInspector /XML .*logon-task\.xml", output);
        Assert.Matches(@"<Arguments>.*serve --http http://0\.0\.0\.0:5599 --token-file "".*remote\.token""</Arguments>", output);
        Assert.Contains("<LogonType>InteractiveToken</LogonType>", output, StringComparison.Ordinal);
        Assert.Contains("<RunLevel>HighestAvailable</RunLevel>", output, StringComparison.Ordinal);
        Assert.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>", output, StringComparison.Ordinal);
        Assert.DoesNotContain(token, output[..output.IndexOf("on the host:", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(tokenFile)!, "logon-task.xml")));
        Assert.Contains("planned: netsh advfirewall firewall add rule name=WpfAgentInspector dir=in action=allow protocol=TCP localport=5599 remoteip=localsubnet profile=any", output, StringComparison.Ordinal);
        Assert.Matches(@"on the host: wpf-agent-inspector install --remote http://[\d.]+:5599/mcp --token \S+ --name wpf-agent-inspector-vm", output);
        Assert.Matches(@"on the host: wpf-agent-inspector install --remote http://[a-z0-9-]+\.mshome\.net:5599/mcp", output);
        Assert.Contains(" --token " + token + " ", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Serve_OnAPortInUse_EndsWithExitCodeOne()
    {
        var (exit, output) = await CliAsync(["serve", "--http", "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture), TokenOption, Token], ServerProcess.IsolatedEnvironment());

        Assert.Equal(1, exit);
        Assert.Contains("Failed to bind to address", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallRemote_RegistersTheVmServerBesideTheLocalOne()
    {
        var environment = ServerProcess.IsolatedEnvironment();
        var claude = Path.Combine(environment["WPF_AGENT_INSPECTOR_HOME"], ".claude");

        Directory.CreateDirectory(claude);
        environment["CLAUDE_CONFIG_DIR"] = claude;
        environment["PATH"] = FakeClaude.PathWithoutClaude();

        await CliAsync(["install", "--client", "claude-code"], environment);

        var (exit, output) = await CliAsync(["install", "--client", "claude-code", "--remote", Endpoint, TokenOption, Token, "--name", "wpf-agent-inspector-vm"], environment);
        var config = await File.ReadAllTextAsync(Path.Combine(claude, ".claude.json"), TestContext.Current.CancellationToken);

        Assert.Equal(0, exit);
        Assert.Contains("registered wpf-agent-inspector-vm (" + Endpoint + ")", output, StringComparison.Ordinal);
        Assert.Contains("\"wpf-agent-inspector\"", config, StringComparison.Ordinal);
        Assert.Contains("\"Bearer " + Token + "\"", config, StringComparison.Ordinal);
    }

    private async Task<McpClient> ConnectAsync(string token)
    {
        var options = new HttpClientTransportOptions { Endpoint = new Uri(Endpoint), AdditionalHeaders = new Dictionary<string, string>(StringComparer.Ordinal) { ["Authorization"] = "Bearer " + token } };

        return await McpClient.CreateAsync(new HttpClientTransport(options), cancellationToken: TestContext.Current.CancellationToken);
    }

    private static string Text(ModelContextProtocol.Protocol.CallToolResult result) =>
        string.Join("\n", result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(static block => block.Text));

    private string[] Authorized => [UrlOption, Endpoint, TokenOption, Token];

    private static async Task<(int Exit, string Output)> CliAsync(string[] arguments, Dictionary<string, string> environment)
    {
        var start = Dotnet(arguments, environment.Append(new("WPF_AGENT_INSPECTOR_UPDATE", "0")));

        using var process = Process.Start(start) ?? throw new InvalidOperationException("wpf-agent-inspector did not start");
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

        await process.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

        return (process.ExitCode, await output + await error);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);

        listener.Start();

        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static async Task WaitForPortAsync(Process process, int port)
    {
        for (var attempt = 0; attempt < 120; attempt++)
        {
            if (process.HasExited)
                throw new InvalidOperationException("the HTTP server exited with code " + process.ExitCode.ToString(CultureInfo.InvariantCulture));

            try
            {
                using var probe = new TcpClient();

                await probe.ConnectAsync(IPAddress.Loopback, port, TestContext.Current.CancellationToken);

                return;
            }
            catch (SocketException)
            {
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
        }

        throw new TimeoutException("the HTTP server did not listen on port " + port.ToString(CultureInfo.InvariantCulture) + " within 30 s");
    }

    private static ProcessStartInfo Dotnet(IEnumerable<string> arguments, IEnumerable<KeyValuePair<string, string>> environment)
    {
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Repository.Root };

        foreach (var argument in arguments.Prepend(Repository.Server))
            start.ArgumentList.Add(argument);

        foreach (var (name, value) in environment)
            start.Environment[name] = value;

        return start;
    }
}
