using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Guard;

namespace WpfAgentInspector.UnitTests;

public sealed class GuardAdviceTests
{
    private const string BeforeDone = "Before calling UI work done: audit_ui, and one assert per criterion a user can see.";

    [Theory]
    [InlineData("Bash", "cat > Tests/MainWindowTests.cs <<'EOF'\nusing FlaUI.Core.Definitions;\nusing FlaUI.UIA3;\nEOF")]
    [InlineData("Bash", "grep -n FlaUI run.log")]
    [InlineData("Bash", "git show HEAD:Utilities/PhysicalScreenCapture.cs")]
    [InlineData("Bash", "echo \"the UI tests use FlaUI, not CopyFromScreen\" >> notes.md")]
    [InlineData("Bash", "python - <<'EOF'\nfrom pathlib import Path\nPath('T.cs').write_text(\"\"\"using FlaUI.Core;\"\"\")\nEOF")]
    [InlineData("Bash", "rm -rf FlaUI.Tests && ls tools/take_screenshot.py")]
    [InlineData("PowerShell", "Get-Content run.log | Select-String '^\\s+at (UITests|FlaUI)'")]
    [InlineData("PowerShell", "@'\nusing FlaUI.Core.Definitions;\n'@ | Set-Content Tests/X.cs")]
    [InlineData("PowerShell", "$body = \"[System.Windows.Automation.AutomationElement]\"; Add-Content notes.md $body")]
    [InlineData("PowerShell", "$source = Get-Content FlaUI.Tests.cs")]
    public void PreToolUse_ACommandThatOnlyNamesALibrary_IsAllowed(string tool, string command) =>
        Assert.Equal(GuardAction.Allow, GuardPolicy.PreToolUse(Shell(tool, command), wpfContext: true).Action);

    [Theory]
    [InlineData("Bash", "powershell -NoProfile -Command \"$g.CopyFromScreen(0,0,0,0,$s)\"")]
    [InlineData("Bash", "python -c \"import pyautogui; pyautogui.screenshot()\"")]
    [InlineData("Bash", "python - <<'EOF'\nimport pyautogui\npyautogui.screenshot('a.png')\nEOF")]
    [InlineData("Bash", "cd tools && ./screenshot.ps1")]
    [InlineData("PowerShell", "Add-Type -AssemblyName UIAutomationClient; $root = [System.Windows.Automation.AutomationElement]::RootElement")]
    [InlineData("PowerShell", "$g = [Drawing.Graphics]::FromImage($b)\n$g.CopyFromScreen(0, 0, 0, 0, $b.Size)")]
    public void PreToolUse_ACommandThatRunsACapture_IsDenied(string tool, string command) =>
        Assert.Equal(GuardAction.Deny, GuardPolicy.PreToolUse(Shell(tool, command), wpfContext: true).Action);

    [Theory]
    [InlineData("Bash", "cd src && dotnet build App.csproj", "Context")]
    [InlineData("Bash", "\"C:/VS/MSBuild.exe\" App.sln", "Context")]
    [InlineData("PowerShell", "if ($?) { dotnet run --project App }", "Context")]
    [InlineData("Bash", "echo \"next: dotnet build\"", "Allow")]
    [InlineData("Bash", "grep -c \"dotnet build\" ci.log", "Allow")]
    [InlineData("Bash", "git commit -m \"fix the msbuild target\"", "Allow")]
    [InlineData("Bash", "dotnet build-server shutdown", "Allow")]
    [InlineData("PowerShell", "Get-Process MSBuild | Stop-Process", "Allow")]
    public void PostToolUse_RemindsAfterACommandThatBuildsOrRuns_NotAfterOneThatNamesIt(string tool, string command, string expected) =>
        Assert.Equal(expected, GuardPolicy.PostToolUse(Shell(tool, command), wpfContext: true).Action.ToString());

    [Theory]
    [InlineData("mcp__terse-sharp__edit_text", "Context")]
    [InlineData("mcp__terse-sharp__xaml_set_property", "Context")]
    [InlineData("mcp__files__write_file", "Context")]
    [InlineData("mcp__terse-sharp__xaml_find", "Allow")]
    [InlineData("mcp__terse-sharp__xaml_outline", "Allow")]
    [InlineData("mcp__terse-sharp__read_text", "Allow")]
    [InlineData("mcp__set_editor__open_file", "Allow")]
    public void PostToolUse_RemindsAfterAnMcpToolThatWritesXaml_NotAfterOneThatReadsIt(string tool, string expected) =>
        Assert.Equal(expected, GuardPolicy.PostToolUse(new HookPayload("PostToolUse", tool, string.Empty, "Views/MainWindow.xaml", ".", "s"), wpfContext: true).Action.ToString());

    [Fact]
    public void PostToolUse_ADryRunEdit_IsNotAWrite()
    {
        var payload = HookPayload.Parse("""{"hook_event_name":"PostToolUse","tool_name":"mcp__terse-sharp__edit_text","tool_input":{"path":"App.xaml","dryRun":true},"cwd":"."}""");

        Assert.Equal(GuardAction.Allow, GuardPolicy.PostToolUse(payload, wpfContext: true).Action);
    }

    [Fact]
    public void ReminderAndInstructions_EndWithTheEvidenceToCollect_AndAreNotLongerThanBefore()
    {
        Assert.EndsWith(BeforeDone, GuardPolicy.NudgeText, StringComparison.Ordinal);
        Assert.EndsWith(BeforeDone, McpHost.Instructions, StringComparison.Ordinal);
        Assert.InRange(GuardPolicy.NudgeText.Length, 1, 294);
        Assert.InRange(McpHost.Instructions.Length, 1, 588);
    }

    [Fact]
    public void SessionTextAndDenyReason_Recommend_InsteadOfForbidding() =>
        Assert.DoesNotMatch("(?i)never|forbid|do not", GuardPolicy.SessionText + GuardPolicy.DenyReason);

    private static HookPayload Shell(string tool, string command) => new("PreToolUse", tool, command, string.Empty, ".", "session");
}
