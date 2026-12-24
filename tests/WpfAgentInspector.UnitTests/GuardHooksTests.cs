using System.Text.Json.Nodes;
using WpfAgentInspector.Server.Install;

namespace WpfAgentInspector.UnitTests;

public sealed class GuardHooksTests
{
    private const string Foreign = """{"matcher":"Read","hooks":[{"type":"command","command":"terse guard"}]},{"matcher":"Bash","hooks":[{"type":"command","command":"wpf-agent-inspector guardian"}]}""";

    [Fact]
    public void Installed_ByDefault_RegistersOnlyTheReminders()
    {
        var hooks = GuardHooks.Installed([], strict: false)["hooks"]!.AsObject();

        Assert.Equal(["PostToolUse", "SessionStart"], hooks.Select(static pair => pair.Key));
        Assert.Equal("wpf-agent-inspector guard --post", hooks["PostToolUse"]![0]!["hooks"]![0]!["command"]!.GetValue<string>());
        Assert.Equal("wpf-agent-inspector guard --session", hooks["SessionStart"]![0]!["hooks"]![0]!["command"]!.GetValue<string>());
    }

    [Fact]
    public void Installed_Strict_AddsADenyingHookForShellCommandsOnly()
    {
        var root = GuardHooks.Installed([], strict: true);
        var entry = root["hooks"]!["PreToolUse"]![0]!;

        Assert.Equal("Bash|PowerShell", entry["matcher"]!.GetValue<string>());
        Assert.Equal("wpf-agent-inspector guard --strict", entry["hooks"]![0]!["command"]!.GetValue<string>());
        Assert.True(GuardHooks.IsStrict(root) && GuardHooks.IsCurrent(root));
    }

    [Fact]
    public void Installed_OverTheHookOfAnOlderVersion_RemovesItAndKeepsEveryForeignHook()
    {
        var before = Settings(Foreign + """,{"matcher":"Bash|PowerShell|mcp__.*","hooks":[{"type":"command","command":"wpf-agent-inspector guard","timeout":15}]},{"matcher":"Bash","hooks":[{"type":"command","command":"wpf-agent-inspector guard"},{"type":"command","command":"mine"}]}""");
        var after = GuardHooks.Installed(before, strict: false);

        Assert.True(GuardHooks.Denies(before));
        Assert.False(GuardHooks.Denies(after));
        Assert.Equal("[" + Foreign + """,{"matcher":"Bash","hooks":[{"type":"command","command":"mine"}]}]""", after["hooks"]!["PreToolUse"]!.ToJsonString());
        Assert.Contains("removed the hook that denied commands", GuardHooks.Outcome(before, strict: false), StringComparison.Ordinal);
        Assert.Equal("guard reminders", GuardHooks.Outcome(after, strict: false));
    }

    [Fact]
    public void Refreshed_RewritesOnlyTheEntriesThatExist()
    {
        var before = JsonNode.Parse("""{"hooks":{"PostToolUse":[{"matcher":"old","hooks":[{"type":"command","command":"wpf-agent-inspector guard --post"}]}]}}""")!.AsObject();
        var after = GuardHooks.Refreshed(before);

        Assert.False(GuardHooks.IsCurrent(before));
        Assert.True(GuardHooks.IsCurrent(after));
        Assert.Equal(["PostToolUse"], after["hooks"]!.AsObject().Select(static pair => pair.Key));
        Assert.StartsWith("Bash|PowerShell|Edit", after["hooks"]!["PostToolUse"]![0]!["matcher"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public void Uninstalled_RemovesOnlyOurHooks()
    {
        var before = Settings(Foreign);
        var after = GuardHooks.Uninstalled(GuardHooks.Installed(before, strict: true));

        Assert.False(GuardHooks.IsPresent(after));
        Assert.Equal(before.ToJsonString(), after.ToJsonString());
    }

    private static JsonObject Settings(string preToolUse) => JsonNode.Parse("{\"hooks\":{\"PreToolUse\":[" + preToolUse + "]}}")!.AsObject();
}
