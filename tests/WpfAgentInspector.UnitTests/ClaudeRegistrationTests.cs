using System.IO;
using System.Text.Json.Nodes;
using WpfAgentInspector.Server.Install;

namespace WpfAgentInspector.UnitTests;

[Collection(nameof(EnvironmentCollection))]
public sealed class ClaudeRegistrationTests : IDisposable
{
    private const string Entry = """{"mcpServers":{"wpf-agent-inspector":{"type":"stdio","command":"wpf-agent-inspector","args":["serve"],"env":{"A":"1"}}}}""";
    private const string Empty = """{"mcpServers":{}}""";
    private const string Working = "copy /y \"%~dp0%2.json\" \"%CLAUDE_CONFIG_DIR%\\.claude.json\" >nul";

    private static readonly RegistrationTarget Local = new(ClientRegistrar.ServerName, null, null);

    private readonly string home = Directory.CreateTempSubdirectory("wpf-agent-inspector-claude-").FullName;
    private readonly string? previousHome = Environment.GetEnvironmentVariable("WPF_AGENT_INSPECTOR_HOME");
    private readonly string? previousClaude = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");

    public ClaudeRegistrationTests()
    {
        Environment.SetEnvironmentVariable("WPF_AGENT_INSPECTOR_HOME", home);
        Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", home);
    }

    private string Config => Path.Combine(home, ".claude.json");

    private string Calls => Path.Combine(home, "fake claude", "calls.txt");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("WPF_AGENT_INSPECTOR_HOME", previousHome);
        Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", previousClaude);
    }

    [Fact]
    public async Task Register_WithTheCli_LetsClaudeWriteTheEntry()
    {
        var answer = await ClientRegistrar.RegisterAsync("claude-code", Local, await ToolsAsync(Working), Token);

        Assert.Equal(new InstallAnswer("registered claude-code -> " + Config + " (through claude mcp add)", 0), answer);
        Assert.Equal(["mcp add --scope user wpf-agent-inspector -- wpf-agent-inspector serve"], await File.ReadAllLinesAsync(Calls, Token));
        Assert.Equal(Entry, await File.ReadAllTextAsync(Config, Token));
    }

    [Theory]
    [InlineData("echo boom 1>&2\r\nexit /b 1", 30, "claude exited 1: boom")]
    [InlineData("ping -n 60 127.0.0.1 >nul", 0.5, "claude did not answer within 0.5 s")]
    [InlineData("exit /b 0", 30, "claude exited 0 and this file does not show the change")]
    public async Task Register_WhenTheCliFails_EditsTheFileAndSaysWhy(string script, double seconds, string reason)
    {
        var answer = await ClientRegistrar.RegisterAsync("claude-code", Local, await ToolsAsync(script, seconds), Token);

        Assert.Equal(new InstallAnswer("registered claude-code -> " + Config + " (edited the file: " + reason + ")", 0), answer);
        Assert.Equal("serve", (await JsonFile.LoadAsync(Config, Token))!["mcpServers"]!["wpf-agent-inspector"]!["args"]![0]!.GetValue<string>());
    }

    [Fact]
    public async Task Register_ARightEntry_IsLeftAloneWithTheUsersOwnFields()
    {
        await File.WriteAllTextAsync(Config, Entry, Token);

        var answer = await ClientRegistrar.RegisterAsync("claude-code", Local, await ToolsAsync(Working), Token);

        Assert.Equal(new InstallAnswer("registered claude-code -> " + Config + " (already there)", 0), answer);
        Assert.False(File.Exists(Calls));
        Assert.Equal(Entry, await File.ReadAllTextAsync(Config, Token));
    }

    [Fact]
    public async Task Register_ADifferentEntry_IsRemovedThroughTheCliFirst()
    {
        await File.WriteAllTextAsync(Config, Entry.Replace("serve", "old", StringComparison.Ordinal), Token);

        var answer = await ClientRegistrar.RegisterAsync("claude-code", Local, await ToolsAsync(Working), Token);

        Assert.Equal(0, answer.ExitCode);
        Assert.Equal(["mcp remove --scope user wpf-agent-inspector", "mcp add --scope user wpf-agent-inspector -- wpf-agent-inspector serve"], await File.ReadAllLinesAsync(Calls, Token));
        Assert.Equal(Entry, await File.ReadAllTextAsync(Config, Token));
    }

    [Fact]
    public async Task Register_WhenASessionDropsTheEntryAgain_ReportsTheLostWrite()
    {
        var tools = await ToolsAsync(Working) with { Settle = token => File.WriteAllTextAsync(Config, Empty, token) };
        var answer = await ClientRegistrar.RegisterAsync("claude-code", Local, tools, Token);

        Assert.Equal(new InstallAnswer("NOT registered claude-code -> " + Config + ": the entry was written and then removed again - close every Claude Code session and run install once more", 1), answer);
    }

    [Fact]
    public async Task RegisterRemote_KeepsTheTokenOffTheCommandLineAndOutOfTheAnswer()
    {
        var remote = new RegistrationTarget("wpf-agent-inspector-vm", "http://10.0.0.5:5590/mcp", "secret");
        var answer = await ClientRegistrar.RegisterAsync("claude-code", remote, await ToolsAsync(Working), Token);

        Assert.Equal(new InstallAnswer("registered wpf-agent-inspector-vm (http://10.0.0.5:5590/mcp) with claude-code -> " + Config + " (edited the file: the bearer token stays off the command line)", 0), answer);
        Assert.False(File.Exists(Calls));
        Assert.Equal("Bearer secret", (await JsonFile.LoadAsync(Config, Token))!["mcpServers"]!["wpf-agent-inspector-vm"]!["headers"]!["Authorization"]!.GetValue<string>());
    }

    [Fact]
    public async Task Unregister_GoesThroughTheCli_AndReportsAnEntryThatCameBack()
    {
        await File.WriteAllTextAsync(Config, Entry, Token);

        var tools = await ToolsAsync(Working);
        var returned = await ClientRegistrar.UnregisterAsync("claude-code", ClientRegistrar.ServerName, tools with { Settle = token => File.WriteAllTextAsync(Config, Entry, token) }, Token);
        var removed = await ClientRegistrar.UnregisterAsync("claude-code", ClientRegistrar.ServerName, tools, Token);

        Assert.Equal(new InstallAnswer("NOT removed from claude-code -> " + Config + ": the entry was removed and then written again - close every Claude Code session and run uninstall once more", 1), returned);
        Assert.Equal(new InstallAnswer("removed wpf-agent-inspector from claude-code (through claude mcp remove)", 0), removed);
        Assert.Equal(Empty, await File.ReadAllTextAsync(Config, Token));
    }

    [Fact]
    public async Task WriteAsync_ANameTheCliRefuses_NeverReachesTheCommandLine()
    {
        var change = new EntryChange("a&b", new JsonObject { ["command"] = "x", ["args"] = new JsonArray("y") });
        var write = await EntryWriter.WriteAsync(ClientRegistrar.Known()[0], change, await ToolsAsync(Working), Token);

        Assert.EndsWith("(edited the file: claude takes only letters, digits, - and _ in a name)", write.Line, StringComparison.Ordinal);
        Assert.False(File.Exists(Calls));
        Assert.True(change.HoldsIn(await JsonFile.LoadAsync(Config, Token), "mcpServers"));
    }

    [Fact]
    public async Task Describe_AMissingEntry_NamesTheFileAndTheAdvice_AndARegisteredOneDoesNot()
    {
        var missing = await ClientRegistrar.DescribeAsync(ClientRegistrar.Known()[0], Token);

        await File.WriteAllTextAsync(Config, Entry, Token);

        Assert.StartsWith("client claude-code NotFound  " + Config + "\n  this file has no wpf-agent-inspector entry", missing, StringComparison.Ordinal);
        Assert.EndsWith("close every Claude Code session and run install once more", missing, StringComparison.Ordinal);
        Assert.Equal("client claude-code Registered  " + Config, await ClientRegistrar.DescribeAsync(ClientRegistrar.Known()[0], Token));
    }

    [Fact]
    public async Task FromPath_TakesTheFirstFolderThatHoldsClaude_AndIgnoresRelativeOnes()
    {
        var fake = (await ToolsAsync(Working)).Claude!.Executable;
        var path = string.Join(Path.PathSeparator, ".", home, "\"" + Path.GetDirectoryName(fake) + "\"");

        Assert.Equal(fake, InstallTools.FromPath(path).Claude?.Executable);
        Assert.Null(InstallTools.FromPath(home).Claude);
        Assert.Null(InstallTools.FromPath(null).Claude);
    }

    [Theory]
    [InlineData("wpf-agent-inspector_2", true)]
    [InlineData("-s", false)]
    [InlineData("a b", false)]
    [InlineData("", false)]
    public void Accepts_OnlyNamesClaudeTakes(string name, bool accepted) => Assert.Equal(accepted, ClaudeCli.Accepts(name));

    private async Task<InstallTools> ToolsAsync(string script, double seconds = 30)
    {
        var folder = Directory.CreateDirectory(Path.Combine(home, "fake claude")).FullName;
        var executable = Path.Combine(folder, "claude.cmd");

        await File.WriteAllTextAsync(executable, "@echo off\r\necho %*>>\"%~dp0calls.txt\"\r\n" + script + "\r\n", Token);
        await File.WriteAllTextAsync(Path.Combine(folder, "add.json"), Entry, Token);
        await File.WriteAllTextAsync(Path.Combine(folder, "remove.json"), Empty, Token);

        return new(new ClaudeCli(executable, TimeSpan.FromSeconds(seconds)), static _ => Task.CompletedTask);
    }
}
