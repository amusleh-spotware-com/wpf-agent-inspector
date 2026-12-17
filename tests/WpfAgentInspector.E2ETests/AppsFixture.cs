using System.Diagnostics;

namespace WpfAgentInspector.E2ETests;

public sealed partial class AppsFixture : IAsyncLifetime
{
    private readonly List<Process> started = [];

    public ServerProcess Server { get; private set; } = null!;

    public string LaunchAnswer { get; private set; } = string.Empty;

    public string AttachNet10Answer { get; private set; } = string.Empty;

    public string AttachNet48Answer { get; private set; } = string.Empty;

    public int Net11 { get; private set; }

    public int Net10 { get; private set; }

    public int Net48 { get; private set; }

    public async ValueTask InitializeAsync()
    {
        var token = TestContext.Current.CancellationToken;

        Server = await ServerProcess.StartAsync(ServerProcess.IsolatedEnvironment(), token);
        LaunchAnswer = await Server.CallAsync("launch", new() { ["path"] = Repository.Sample("Net11"), ["args"] = new[] { "--second" } }, token);
        Net11 = Pid(LaunchAnswer);
        Net10 = await StartAsync("Net10");
        Net48 = await StartAsync("Net48");
        AttachNet10Answer = await Server.CallAsync("attach", new() { ["app"] = Net10.ToString(CultureInfo.InvariantCulture) }, token);
        AttachNet48Answer = await Server.CallAsync("attach", new() { ["app"] = Net48.ToString(CultureInfo.InvariantCulture) }, token);
    }

    public async ValueTask DisposeAsync()
    {
        await Server.DisposeAsync();

        foreach (var processId in new[] { Net11, Net10, Net48 }.Where(static id => id > 0))
            KillQuietly(processId);

        foreach (var process in started)
            process.Dispose();
    }

    public Task<string> CallAsync(string tool, Dictionary<string, object?> arguments) =>
        Server.CallAsync(tool, arguments, TestContext.Current.CancellationToken);

    public Task<string> Net11Async(string tool, Dictionary<string, object?> arguments)
    {
        arguments["app"] = Net11.ToString(CultureInfo.InvariantCulture);

        return CallAsync(tool, arguments);
    }

    public static int Pid(string answer)
    {
        var match = MyRegex.Match(answer);

        return match.Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : throw new InvalidOperationException("no pid in: " + answer);
    }

    public static void KillQuietly(int processId)
    {
        if (!Process.TryGetProcessById(processId, out var process))
            return;

        using (process)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(10_000);
        }
    }

    private async Task<int> StartAsync(string runtime)
    {
        var process = Process.Start(new ProcessStartInfo(Repository.Sample(runtime)) { UseShellExecute = false }) ?? throw new InvalidOperationException("the sample did not start");

        started.Add(process);
        await WaitForWindowAsync(process);

        return process.Id;
    }

    private static async Task WaitForWindowAsync(Process process)
    {
        var clock = Stopwatch.StartNew();

        while (clock.Elapsed < TimeSpan.FromSeconds(60) && !process.HasExited)
        {
            process.Refresh();

            if (process.MainWindowHandle != 0)
                return;

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new InvalidOperationException("the sample showed no window: exited=" + process.HasExited);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^(launched|attached) (\d+) ")]
    private static partial System.Text.RegularExpressions.Regex MyRegex { get; }
}

[CollectionDefinition(nameof(AppsCollection))]
public sealed class AppsCollection : ICollectionFixture<AppsFixture>;
