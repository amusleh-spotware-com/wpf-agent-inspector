using System.ComponentModel;
using System.Diagnostics;

namespace WpfAgentInspector.Server.Install;

internal sealed record ClaudeCli(string Executable, TimeSpan Timeout)
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);
    private static readonly string[] FileNames = ["claude.exe", "claude.cmd"];

    public static ClaudeCli? Find(string? path) =>
        (path ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static directory => directory.Trim('"'))
            .Where(static directory => Path.IsPathFullyQualified(directory))
            .SelectMany(static directory => FileNames.Select(name => Path.Combine(directory, name)))
            .FirstOrDefault(static file => File.Exists(file)) is { } executable
                ? new ClaudeCli(executable, DefaultTimeout)
                : null;

    public static bool Accepts(string name) =>
        name is [not '-', ..] && name.All(static letter => char.IsAsciiLetterOrDigit(letter) || letter is '-' or '_');

    public async Task<string?> RunAsync(string configDirectory, string[] arguments, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        deadline.CancelAfter(Timeout);

        try
        {
            using var process = Process.Start(StartInfo(configDirectory, arguments));

            return process is null ? "claude did not start" : await ProblemAsync(process, deadline.Token).ConfigureAwait(false);
        }
        catch (Win32Exception exception)
        {
            return "claude did not run: " + exception.Message;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return "claude did not answer within " + Timeout.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture) + " s";
        }
    }

    private static async Task<string?> ProblemAsync(Process process, CancellationToken cancellationToken)
    {
        try
        {
            process.StandardInput.Close();

            var error = process.StandardError.ReadToEndAsync(cancellationToken).WaitAsync(cancellationToken);
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken).WaitAsync(cancellationToken);

            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

            return process.ExitCode is 0 ? null : Failure(process.ExitCode, await error.ConfigureAwait(false) + "\n" + await output.ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);

            throw;
        }
    }

    private static string Failure(int exitCode, string text) =>
        "claude exited " + exitCode.ToString(CultureInfo.InvariantCulture)
        + (text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is [var first, ..] ? ": " + first : string.Empty);

    private ProcessStartInfo StartInfo(string configDirectory, string[] arguments)
    {
        var start = new ProcessStartInfo(Executable, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(Executable),
        };

        if (!configDirectory.Equals(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), StringComparison.OrdinalIgnoreCase))
            start.Environment["CLAUDE_CONFIG_DIR"] = configDirectory;

        return start;
    }
}
