using System.IO;
using System.Text.Json.Nodes;
using WpfAgentInspector.Server.Guard;

namespace WpfAgentInspector.UnitTests;

public sealed class GuardPolicyTests
{
    [Theory]
    [InlineData("Bash", "powershell -c \"Add-Type -AssemblyName System.Drawing; $g.CopyFromScreen(0,0,0,0,$s)\"")]
    [InlineData("PowerShell", "Add-Type -AssemblyName UIAutomationClient; [System.Windows.Automation.AutomationElement]::RootElement")]
    [InlineData("Bash", "python -c \"import pyautogui; pyautogui.screenshot('a.png')\"")]
    [InlineData("Bash", "python -c \"from pywinauto import Application\"")]
    [InlineData("Bash", "nircmd.exe savescreenshot shot.png")]
    [InlineData("PowerShell", "Take-Screenshot -Path a.png")]
    public void PreToolUse_InAWpfWorkspace_DeniesScreenCapturesAndUiAutomation(string tool, string command)
    {
        var verdict = GuardPolicy.PreToolUse(Payload(tool, command), wpfContext: true);

        Assert.Equal(GuardAction.Deny, verdict.Action);
        Assert.Contains("screenshot (PNG of any element)", verdict.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Bash", "git commit -m \"add FlaUI screenshot tests\"")]
    [InlineData("Bash", "dotnet test UiTests.csproj --filter FlaUI")]
    [InlineData("Bash", "mkdir screenshots")]
    [InlineData("Bash", "dotnet build App.sln")]
    public void PreToolUse_LeavesUnrelatedCommandsAlone(string tool, string command) =>
        Assert.Equal(GuardAction.Allow, GuardPolicy.PreToolUse(Payload(tool, command), wpfContext: true).Action);

    [Fact]
    public void PreToolUse_OutsideAWpfWorkspace_AllowsEverything() =>
        Assert.Equal(GuardAction.Allow, GuardPolicy.PreToolUse(Payload("Bash", "pyautogui.screenshot()"), wpfContext: false).Action);

    [Theory]
    [InlineData("mcp__computer-use__screenshot", "Deny")]
    [InlineData("mcp__cua-driver__click", "Deny")]
    [InlineData("mcp__desktop__take_screenshot", "Deny")]
    [InlineData("mcp__claude-in-chrome__computer", "Allow")]
    [InlineData("mcp__wpf-agent-inspector__screenshot", "Allow")]
    [InlineData("mcp__terse-sharp__read_text", "Allow")]
    public void PreToolUse_ScreenMcpTools_AreDeniedButBrowserAndWpfAgentInspectorAreNot(string tool, string expected) =>
        Assert.Equal(expected, GuardPolicy.PreToolUse(Payload(tool, string.Empty), wpfContext: true).Action.ToString());

    [Theory]
    [InlineData("Edit", "", "Views/MainWindow.xaml", "Context")]
    [InlineData("Write", "", "Views/MainWindow.xaml.cs", "Context")]
    [InlineData("Bash", "dotnet build App.sln", "", "Context")]
    [InlineData("Edit", "", "Services/Orders.cs", "Allow")]
    [InlineData("Bash", "git status", "", "Allow")]
    public void PostToolUse_NudgesAfterUiChanges(string tool, string command, string file, string expected) =>
        Assert.Equal(expected, GuardPolicy.PostToolUse(new HookPayload("PostToolUse", tool, command, file, ".", "s"), wpfContext: true).Action.ToString());

    [Fact]
    public void Render_Deny_IsAClaudeCodePreToolUseDecision()
    {
        var json = JsonNode.Parse(GuardEntry.Render(GuardHook.PreToolUse, new GuardVerdict(GuardAction.Deny, "why"))!)!;

        Assert.Equal("deny", json["hookSpecificOutput"]!["permissionDecision"]!.GetValue<string>());
        Assert.Equal("why", json["hookSpecificOutput"]!["permissionDecisionReason"]!.GetValue<string>());
    }

    [Fact]
    public void Render_SessionContext_IsAdditionalContext()
    {
        var json = JsonNode.Parse(GuardEntry.Render(GuardHook.SessionStart, GuardPolicy.SessionStart(wpfContext: true))!)!;

        Assert.Equal("SessionStart", json["hookSpecificOutput"]!["hookEventName"]!.GetValue<string>());
        Assert.Contains("wpf-agent-inspector", json["hookSpecificOutput"]!["additionalContext"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Null(GuardEntry.Render(GuardHook.SessionStart, GuardPolicy.SessionStart(wpfContext: false)));
    }

    [Fact]
    public void Payload_ParsesClaudeCodeHookJson()
    {
        var payload = HookPayload.Parse("""{"hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"ls"},"cwd":"C:\\repo","session_id":"abc"}""");

        Assert.Equal(new HookPayload("PreToolUse", "Bash", "ls", string.Empty, "C:\\repo", "abc"), payload);
    }

    [Fact]
    public async Task WpfWorkspace_DetectsAUseWpfProjectBelowTheRoot()
    {
        var root = Directory.CreateTempSubdirectory("wpf-agent-inspector-guard-").FullName;
        var project = Directory.CreateDirectory(Path.Combine(root, "src", "App")).FullName;

        await File.WriteAllTextAsync(Path.Combine(root, "App.slnx"), "<Solution />", TestContext.Current.CancellationToken);
        Assert.False(await WpfWorkspace.ContainsWpfAsync(project, TestContext.Current.CancellationToken) && !AgentPipes.Any());

        await File.WriteAllTextAsync(Path.Combine(project, "App.csproj"), "<Project><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>", TestContext.Current.CancellationToken);
        Assert.True(await WpfWorkspace.ContainsWpfAsync(project, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RunAsync_DeniesThroughStdout()
    {
        var root = Directory.CreateTempSubdirectory("wpf-agent-inspector-guard-").FullName;

        await File.WriteAllTextAsync(Path.Combine(root, "App.csproj"), "<Project><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>", TestContext.Current.CancellationToken);

        var input = new StringReader(new JsonObject { ["hook_event_name"] = "PreToolUse", ["tool_name"] = "Bash", ["tool_input"] = new JsonObject { ["command"] = "pyautogui.screenshot()" }, ["cwd"] = root }.ToJsonString());
        var output = new StringWriter();

        Assert.Equal(0, await GuardEntry.RunAsync(GuardHook.PreToolUse, input, output, TestContext.Current.CancellationToken));
        Assert.Contains("\"permissionDecision\":\"deny\"", output.ToString(), StringComparison.Ordinal);
    }

    private static HookPayload Payload(string tool, string command) => new("PreToolUse", tool, command, string.Empty, ".", "session");
}
