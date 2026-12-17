using System.Diagnostics;
using System.Text.Json;

namespace WpfAgentInspector.Server.Sessions;

internal sealed record LaunchRequest(string Path, IReadOnlyList<string> Arguments, string? WorkingDirectory, TimeSpan Timeout);

internal static class Launcher
{
    private const string StartupHooks = "DOTNET_STARTUP_HOOKS";
    private const string XamlSourceVariable = "ENABLE_XAML_DIAGNOSTICS_SOURCE_INFO";

    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);

    public static async Task<LaunchedApp> StartAsync(LaunchRequest request, AgentFiles files, CancellationToken cancellationToken)
    {
        var path = ExistingPath(request.Path);
        var version = await CoreVersionAsync(path, cancellationToken).ConfigureAwait(false);
        var start = await StartInfoAsync(path, request, version, files, cancellationToken).ConfigureAwait(false);
        var startedAt = DateTime.Now;
        var process = Process.Start(start) ?? throw ServerErrors.Launch("the process did not start", "check the path and that the app runs on its own");
        var output = new LaunchOutput();

        Drain(process, output);

        return new(process, version is null ? "inject after first window" : "startup hook (.NET " + version + ")", output, path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? null : path, startedAt);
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

        start.Environment[XamlSourceVariable] = "1";

        if (isDll)
            start.ArgumentList.Add(path);

        foreach (var argument in request.Arguments)
            start.ArgumentList.Add(argument);

        return start;
    }

    private static void Drain(Process process, LaunchOutput output)
    {
        process.OutputDataReceived += (_, line) => output.Add(line.Data);
        process.ErrorDataReceived += (_, line) => output.Add(line.Data);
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

    private static async Task<ProcessStartInfo> StartInfoAsync(string path, LaunchRequest request, string? version, AgentFiles files, CancellationToken cancellationToken)
    {
        var start = StartInfo(path, request);

        if (version is not null)
            start.Environment[StartupHooks] = Hooks(start.Environment.TryGetValue(StartupHooks, out var existing) ? existing : null, await files.AgentAsync(AgentFiles.FrameworkForCore(version), cancellationToken).ConfigureAwait(false));

        return start;
    }

    private static string ExistingPath(string requested)
    {
        if (string.IsNullOrWhiteSpace(requested))
            throw ServerErrors.Launch("path is empty", "pass path=<the built .exe or framework-dependent .dll of the WPF app>");

        var path = System.IO.Path.GetFullPath(requested);

        return File.Exists(path) ? path : throw ServerErrors.Launch(path + " does not exist", "pass the built .exe (or framework-dependent .dll) of the WPF app");
    }

    public static LaunchedApp? Relaunched(LaunchedApp launched)
    {
        if (launched.ImagePath is not { } image)
            return null;

        var candidates = Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(image));
        var successor = candidates
            .Select(candidate => (Process: candidate, Started: SuccessorStart(candidate, launched, image)))
            .Where(static match => match.Started is not null)
            .OrderBy(static match => match.Started)
            .Select(static match => match.Process)
            .FirstOrDefault();

        foreach (var candidate in candidates.Where(candidate => !ReferenceEquals(candidate, successor)))
            candidate.Dispose();

        return successor is null ? null : launched with { Process = successor, Output = new LaunchOutput() };
    }

    private static DateTime? SuccessorStart(Process candidate, LaunchedApp launched, string image)
    {
        try
        {
            var started = candidate.StartTime;

            return candidate.Id != launched.Process.Id && started > StartOf(launched) && string.Equals(candidate.MainModule?.FileName, image, StringComparison.OrdinalIgnoreCase) ? started : null;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    public static bool HasSuccessor(LaunchedApp launched)
    {
        using var successor = Relaunched(launched)?.Process;

        return successor is not null;
    }

    private static DateTime StartOf(LaunchedApp launched)
    {
        try
        {
            return launched.Process.StartTime > launched.StartedAt ? launched.Process.StartTime : launched.StartedAt;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return launched.StartedAt;
        }
    }

    public static async Task<LaunchedApp?> SuccessorAsync(LaunchedApp launched, TimeSpan window, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        var successor = Relaunched(launched);

        while (successor is null && clock.Elapsed < window)
        {
            await Task.Delay(Poll, cancellationToken).ConfigureAwait(false);
            successor = Relaunched(launched);
        }

        return successor;
    }
}
