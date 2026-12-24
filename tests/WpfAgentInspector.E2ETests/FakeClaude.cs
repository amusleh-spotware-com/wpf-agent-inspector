namespace WpfAgentInspector.E2ETests;

internal sealed record FakeClaude(string Directory)
{
    private const string Script = """
        @echo off
        echo %*>>"%~dp0calls.txt"
        copy /y "%~dp0%2.json" "%CLAUDE_CONFIG_DIR%\.claude.json" >nul
        """;

    private const string Added = """{"mcpServers":{"wpf-agent-inspector":{"type":"stdio","command":"wpf-agent-inspector","args":["serve"],"env":{}}}}""";

    public string Path => Directory + System.IO.Path.PathSeparator + PathWithoutClaude();

    public static async Task<FakeClaude> CreateAsync(CancellationToken cancellationToken)
    {
        var directory = Repository.IsolatedDirectory("fake claude");

        await File.WriteAllTextAsync(System.IO.Path.Combine(directory, "claude.cmd"), Script.ReplaceLineEndings("\r\n"), cancellationToken);
        await File.WriteAllTextAsync(System.IO.Path.Combine(directory, "add.json"), Added, cancellationToken);
        await File.WriteAllTextAsync(System.IO.Path.Combine(directory, "remove.json"), """{"mcpServers":{}}""", cancellationToken);

        return new(directory);
    }

    public static string PathWithoutClaude() =>
        string.Join(System.IO.Path.PathSeparator, (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(System.IO.Path.PathSeparator).Where(static directory => !HoldsClaude(directory.Trim().Trim('"'))));

    public Task<string[]> CallsAsync(CancellationToken cancellationToken) => File.ReadAllLinesAsync(System.IO.Path.Combine(Directory, "calls.txt"), cancellationToken);

    private static bool HoldsClaude(string directory) =>
        File.Exists(System.IO.Path.Combine(directory, "claude.exe")) || File.Exists(System.IO.Path.Combine(directory, "claude.cmd"));
}
