using System.IO;
using System.Text.Json.Nodes;
using WpfAgentInspector.Server.Install;

namespace WpfAgentInspector.UnitTests;

[Collection(nameof(EnvironmentCollection))]
public sealed class ClientRegistrarTests : IDisposable
{
    private readonly string home = Directory.CreateTempSubdirectory("wpf-agent-inspector-home-").FullName;
    private readonly string? previousHome = Environment.GetEnvironmentVariable("WPF_AGENT_INSPECTOR_HOME");
    private readonly string? previousClaude = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");

    public ClientRegistrarTests()
    {
        Environment.SetEnvironmentVariable("WPF_AGENT_INSPECTOR_HOME", home);
        Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", Path.Combine(home, ".claude"));
        Directory.CreateDirectory(Path.Combine(home, ".claude"));
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("WPF_AGENT_INSPECTOR_HOME", previousHome);
        Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", previousClaude);
    }

    [Fact]
    public async Task Register_WritesTheStdioServerEntry_AndUnregisterRemovesIt()
    {
        var registered = await ClientRegistrar.RegisterAsync("claude-code", Local, Offline, TestContext.Current.CancellationToken);
        var config = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(home, ".claude", ".claude.json"), TestContext.Current.CancellationToken))!;

        Assert.StartsWith("registered claude-code", registered.Text, StringComparison.Ordinal);
        Assert.Equal("wpf-agent-inspector", config["mcpServers"]!["wpf-agent-inspector"]!["command"]!.GetValue<string>());
        Assert.Equal("serve", config["mcpServers"]!["wpf-agent-inspector"]!["args"]![0]!.GetValue<string>());

        await ClientRegistrar.UnregisterAsync("claude-code", ClientRegistrar.ServerName, Offline, TestContext.Current.CancellationToken);

        var removed = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(home, ".claude", ".claude.json"), TestContext.Current.CancellationToken))!;

        Assert.Null(removed["mcpServers"]!["wpf-agent-inspector"]);
    }

    [Fact]
    public async Task InstallGuard_AddsTheRemindersOnly_KeepsForeignHooks_AndIsIdempotent()
    {
        var settings = Path.Combine(home, ".claude", "settings.json");

        await File.WriteAllTextAsync(settings, """{"hooks":{"PreToolUse":[{"matcher":"Read","hooks":[{"type":"command","command":"terse guard"}]}]}}""", TestContext.Current.CancellationToken);
        await ClientRegistrar.InstallGuardAsync(strict: false, TestContext.Current.CancellationToken);
        await ClientRegistrar.InstallGuardAsync(strict: false, TestContext.Current.CancellationToken);

        var hooks = JsonNode.Parse(await File.ReadAllTextAsync(settings, TestContext.Current.CancellationToken))!["hooks"]!;

        Assert.Single(hooks["PreToolUse"]!.AsArray());
        Assert.Contains("terse guard", hooks["PreToolUse"]!.ToJsonString(), StringComparison.Ordinal);
        Assert.Contains("wpf-agent-inspector guard --post", hooks["PostToolUse"]!.ToJsonString(), StringComparison.Ordinal);
        Assert.Contains("wpf-agent-inspector guard --session", hooks["SessionStart"]!.ToJsonString(), StringComparison.Ordinal);
        Assert.True((await ClientRegistrar.AssetsAsync(TestContext.Current.CancellationToken)).GuardCurrent);
    }

    [Fact]
    public async Task InstallSkill_WritesTheEmbeddedSkill_AndRefreshRewritesAStaleOne()
    {
        await ClientRegistrar.InstallSkillAsync(TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(ClientRegistrar.SkillPath(), "stale", TestContext.Current.CancellationToken);

        var refreshed = await ClientRegistrar.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Contains("installed skill", refreshed, StringComparison.Ordinal);
        Assert.Equal(SkillAsset.Read(), await File.ReadAllTextAsync(ClientRegistrar.SkillPath(), TestContext.Current.CancellationToken));
        Assert.StartsWith("---\nname: wpf-agent-inspector", SkillAsset.Read().ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallGuard_LeavesAnInvalidSettingsFileUntouched()
    {
        var settings = Path.Combine(home, ".claude", "settings.json");
        const string Broken = "{ \"permissions\": { // a comment\n \"allow\": [] } ";

        await File.WriteAllTextAsync(settings, Broken, TestContext.Current.CancellationToken);

        var answer = await ClientRegistrar.InstallGuardAsync(strict: false, TestContext.Current.CancellationToken);

        Assert.StartsWith("skipped guard hooks (not valid JSON", answer, StringComparison.Ordinal);
        Assert.Equal(Broken, await File.ReadAllTextAsync(settings, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Refresh_WithOnlyTheReminders_AddsNoDenyingHook_AndCountsAsCurrent()
    {
        var settings = Path.Combine(home, ".claude", "settings.json");

        await File.WriteAllTextAsync(settings, """{"hooks":{"PostToolUse":[{"matcher":"Bash","hooks":[{"type":"command","command":"wpf-agent-inspector guard --post"}]}],"SessionStart":[{"matcher":"startup","hooks":[{"type":"command","command":"wpf-agent-inspector guard --session"}]}]}}""", TestContext.Current.CancellationToken);

        var refreshed = await ClientRegistrar.RefreshAsync(TestContext.Current.CancellationToken);
        var hooks = JsonNode.Parse(await File.ReadAllTextAsync(settings, TestContext.Current.CancellationToken))!["hooks"]!;

        Assert.Null(hooks["PreToolUse"]);
        Assert.Single(hooks["PostToolUse"]!.AsArray());
        Assert.Single(hooks["SessionStart"]!.AsArray());
        Assert.StartsWith("refreshed guard reminders -> ", refreshed, StringComparison.Ordinal);
        Assert.True(await ClientRegistrar.AssetsAsync(TestContext.Current.CancellationToken) is { GuardInstalled: true, GuardCurrent: true, GuardStrict: false });
        Assert.Null(await ClientRegistrar.RefreshAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Refresh_DropsTheDenyingHookOfAnOlderVersion_AndKeepsAStrictOne()
    {
        var settings = Path.Combine(home, ".claude", "settings.json");

        await File.WriteAllTextAsync(settings, """{"hooks":{"PreToolUse":[{"matcher":"Bash","hooks":[{"type":"command","command":"wpf-agent-inspector guard"}]}]}}""", TestContext.Current.CancellationToken);

        Assert.Contains("removed the hook that denied commands", await ClientRegistrar.RefreshAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.DoesNotContain("PreToolUse", await File.ReadAllTextAsync(settings, TestContext.Current.CancellationToken), StringComparison.Ordinal);

        await ClientRegistrar.InstallGuardAsync(strict: true, TestContext.Current.CancellationToken);

        Assert.Null(await ClientRegistrar.RefreshAsync(TestContext.Current.CancellationToken));
        Assert.Contains("wpf-agent-inspector guard --strict", await File.ReadAllTextAsync(settings, TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Register_VsCode_WritesTheUserMcpFileUnderServers()
    {
        await ClientRegistrar.RegisterAsync("vscode", Local, Offline, TestContext.Current.CancellationToken);

        var config = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(home, "AppData", "Roaming", "Code", "User", "mcp.json"), TestContext.Current.CancellationToken))!;

        Assert.Equal("wpf-agent-inspector", config["servers"]!["wpf-agent-inspector"]!["command"]!.GetValue<string>());
        Assert.Null(config["mcpServers"]);
    }

    [Fact]
    public async Task Unregister_RemovesOnlyTheWpfAgentInspectorHooks()
    {
        var settings = Path.Combine(home, ".claude", "settings.json");

        await File.WriteAllTextAsync(settings, """{"hooks":{"PreToolUse":[{"matcher":"Read","hooks":[{"type":"command","command":"terse guard"}]}]}}""", TestContext.Current.CancellationToken);
        await ClientRegistrar.InstallGuardAsync(strict: false, TestContext.Current.CancellationToken);
        await ClientRegistrar.UnregisterAsync("claude-code", ClientRegistrar.ServerName, Offline, TestContext.Current.CancellationToken);

        var text = await File.ReadAllTextAsync(settings, TestContext.Current.CancellationToken);

        Assert.Contains("terse guard", text, StringComparison.Ordinal);
        Assert.DoesNotContain("wpf-agent-inspector guard", text, StringComparison.Ordinal);
    }

    private static readonly RegistrationTarget Local = new(ClientRegistrar.ServerName, null, null);
    private static readonly InstallTools Offline = new(null, static _ => Task.CompletedTask);

    [Fact]
    public async Task RegisterRemote_WritesAnHttpEntryWithTheBearerHeader_BesideTheLocalOne()
    {
        await ClientRegistrar.RegisterAsync("claude-code", Local, Offline, TestContext.Current.CancellationToken);
        await ClientRegistrar.RegisterAsync("claude-code", new RegistrationTarget("wpf-agent-inspector-vm", "http://172.31.252.65:5590/mcp", "secret"), Offline, TestContext.Current.CancellationToken);

        var servers = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(home, ".claude", ".claude.json"), TestContext.Current.CancellationToken))!["mcpServers"]!;

        Assert.Equal("stdio", servers["wpf-agent-inspector"]!["type"]!.GetValue<string>());
        Assert.Equal("http", servers["wpf-agent-inspector-vm"]!["type"]!.GetValue<string>());
        Assert.Equal("http://172.31.252.65:5590/mcp", servers["wpf-agent-inspector-vm"]!["url"]!.GetValue<string>());
        Assert.Equal("Bearer secret", servers["wpf-agent-inspector-vm"]!["headers"]!["Authorization"]!.GetValue<string>());
    }

    [Fact]
    public async Task RegisterRemote_Cursor_UsesItsUrlShape_AndUnregisterByNameRemovesOnlyThatEntry()
    {
        await ClientRegistrar.RegisterAsync("cursor", Local, Offline, TestContext.Current.CancellationToken);
        await ClientRegistrar.RegisterAsync("cursor", new RegistrationTarget("wpf-agent-inspector-vm", "http://10.0.0.5:5590/mcp", "secret"), Offline, TestContext.Current.CancellationToken);
        await ClientRegistrar.UnregisterAsync("cursor", "wpf-agent-inspector-vm", Offline, TestContext.Current.CancellationToken);

        var servers = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(home, ".cursor", "mcp.json"), TestContext.Current.CancellationToken))!["mcpServers"]!;

        Assert.NotNull(servers["wpf-agent-inspector"]);
        Assert.Null(servers["wpf-agent-inspector-vm"]);
    }

    [Fact]
    public async Task RegisterRemote_WithoutAToken_IsRefusedAndWritesNothing()
    {
        var answer = await ClientRegistrar.RegisterAsync("claude-code", new RegistrationTarget("wpf-agent-inspector-vm", "http://10.0.0.5:5590/mcp", null), Offline, TestContext.Current.CancellationToken);

        Assert.StartsWith("--remote needs --token", answer.Text, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(home, ".claude", ".claude.json")));
    }
}

[CollectionDefinition(nameof(EnvironmentCollection), DisableParallelization = true)]
public sealed class EnvironmentCollection;
