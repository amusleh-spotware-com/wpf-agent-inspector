using System.Diagnostics;
using System.Text.Json;

namespace WpfAgentInspector.Server.Sessions;

internal sealed record LaunchRequest(string Path, IReadOnlyList<string> Arguments, string? WorkingDirectory, TimeSpan Timeout);

internal static class Launcher
{
    private const string StartupHooks = "DOTNET_STARTUP_HOOKS";
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);

    public static async Task<(int ProcessId, string Mode)> StartAsync(LaunchRequest request, AgentFiles files, CancellationToken cancellationToken)
    {
        var path = System.IO.Path.GetFullPath(request.Path);

        if (!File.Exists(path))
            throw ServerErrors.Launch(path + " does not exist", "pass the built .exe (or framework-dependent .dll) of the WPF app");

        var version = await CoreVersionAsync(path, cancellationToken).ConfigureAwait(false);
        var start = StartInfo(path, request);

        if (version is not null)
            start.Environment[StartupHooks] = Hooks(start.Environment.TryGetValue(StartupHooks, out var existing) ? existing : null, await files.AgentAsync(AgentFiles.FrameworkForCore(version), cancellationToken).ConfigureAwait(false));

        var process = Process.Start(start) ?? throw ServerErrors.Launch("the process did not start", "check the path and that the app runs on its own");

        Drain(process);

        return (process.Id, version is null ? "inject after first window" : "startup hook (.NET " + version + ")");
    }

    public static async Task WaitForAgentAsync(int processId, bool hooked, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();

        while (!(hooked ? AgentPipe.Exists(processId) : ProcessCatalog.HasWpfWindow(processId)))
        {
            if (!ProcessCatalog.IsAlive(processId))
                throw ServerErrors.Launch("pid " + processId.ToString(CultureInfo.InvariantCulture) + " exited before it showed a window", "run the app on its own to see why it fails to start");

            if (clock.Elapsed > timeout)
                throw ServerErrors.Launch("pid " + processId.ToString(CultureInfo.InvariantCulture) + " showed no WPF window within " + timeout.TotalSeconds.ToString("0", CultureInfo.InvariantCulture) + " s", "raise timeoutSeconds, or attach later with attach app=" + processId.ToString(CultureInfo.InvariantCulture));

            await Task.Delay(Poll, cancellationToken).ConfigureAwait(false);
        }
    }

    private static ProcessStartInfo StartInfo(string path, LaunchRequest request)
    {
        var isDll = path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
        var start = new ProcessStartInfo(isDll ? "dotnet" : path)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = request.WorkingDirectory ?? System.IO.Path.GetDirectoryName(path)!,
        };

        if (isDll)
            start.ArgumentList.Add(path);

        foreach (var argument in request.Arguments)
            start.ArgumentList.Add(argument);

        return start;
    }

    private static void Drain(Process process)
    {
        process.OutputDataReceived += static (_, _) => { };
        process.ErrorDataReceived += static (_, _) => { };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.StandardInput.Close();
    }

    private static string Hooks(string? existing, string agent) =>
        existing is { Length: > 0 } ? existing + System.IO.Path.PathSeparator + agent : agent;

    public static async Task<string?> CoreVersionAsync(string path, CancellationToken cancellationToken)
    {
        var config = System.IO.Path.ChangeExtension(path, ".runtimeconfig.json");

        if (!File.Exists(config))
            return null;

        await using var stream = new FileStream(config, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        return FrameworkVersion(document.RootElement.GetProperty("runtimeOptions"));
    }

    private static string? FrameworkVersion(JsonElement options)
    {
        if (options.TryGetProperty("framework", out var framework) && framework.TryGetProperty("version", out var single))
            return single.GetString();

        if (!options.TryGetProperty("frameworks", out var frameworks))
            return null;

        foreach (var entry in frameworks.EnumerateArray())
        {
            if (entry.TryGetProperty("version", out var version))
                return version.GetString();
        }

        return null;
    }
}
