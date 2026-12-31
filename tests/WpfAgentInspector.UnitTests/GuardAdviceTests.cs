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
    [InlineData("Bash", "bash -c \"rm ./tools/screenshot.ps1\"")]
    [InlineData("Bash", "bash -lc \"git add tools/screenshot.py\"")]
    [InlineData("Bash", "bash -c \"cat tools/take-screenshot.ps1\"")]
    [InlineData("Bash", "pwsh -Command \"Get-Content tools/screenshot.ps1\"")]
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
    [InlineData("Bash", "pwsh -File tools/screenshot.ps1 out.png")]
    [InlineData("PowerShell", "Add-Type -AssemblyName UIAutomationClient; $root = [System.Windows.Automation.AutomationElement]::RootElement")]
    [InlineData("PowerShell", "$g = [Drawing.Graphics]::FromImage($b)\n$g.CopyFromScreen(0, 0, 0, 0, $b.Size)")]
    public void PreToolUse_ACommandThatRunsACapture_IsDenied(string tool, string command) =>
        Assert.Equal(GuardAction.Deny, GuardPolicy.PreToolUse(Shell(tool, command), wpfContext: true).Action);

    [Theory]
    [InlineData("Bash", "cd src && dotnet build App.csproj", "Build")]
    [InlineData("Bash", "\"C:/VS/MSBuild.exe\" App.sln", "Build")]
    [InlineData("PowerShell", "if ($?) { dotnet run --project App }", "Build")]
    [InlineData("PowerShell", "$msbuild = 'C:\\VS\\MSBuild.exe'\n& $msbuild App.sln", "Build")]
    [InlineData("mcp__terse-sharp__build", "", "Build")]
    [InlineData("mcp__jetbrains__build_solution_start", "", "Build")]
    [InlineData("mcp__plugin_dotnet-msbuild_binlog__binlog_build_graph", "", "None")]
    [InlineData("mcp__terse-sharp__run_tests", "", "None")]
    [InlineData("Bash", "echo \"next: dotnet build\"", "None")]
    [InlineData("Bash", "grep -c \"dotnet build\" ci.log", "None")]
    [InlineData("Bash", "git commit -m \"fix the msbuild target\"", "None")]
    [InlineData("Bash", "dotnet build-server shutdown", "None")]
    [InlineData("PowerShell", "Get-Process MSBuild | Stop-Process", "None")]
    [InlineData("Bash", "python -c \"import pyautogui; pyautogui.screenshot()\"", "Script")]
    [InlineData("Bash", "bash -c \"cat tools/screenshot.ps1\"", "None")]
    [InlineData("mcp__wpf-agent-inspector__launch", "", "Inspect")]
    [InlineData("mcp__wpf-agent-inspector-vm__attach", "", "Inspect")]
    public void Classify_NamesWhatACallDid_NotWhatItsTextMentions(string tool, string command, string expected) =>
        Assert.Equal(expected, UiSteps.Classify(Shell(tool, command)).ToString());

    [Theory]
    [InlineData("mcp__terse-sharp__edit_text", "Edit")]
    [InlineData("mcp__terse-sharp__xaml_set_property", "Edit")]
    [InlineData("mcp__files__write_file", "Edit")]
    [InlineData("mcp__terse-sharp__xaml_find", "None")]
    [InlineData("mcp__terse-sharp__xaml_outline", "None")]
    [InlineData("mcp__terse-sharp__read_text", "None")]
    [InlineData("mcp__set_editor__open_file", "None")]
    public void Classify_AnMcpToolThatWritesXaml_IsAnEdit_AndOneThatReadsItIsNot(string tool, string expected) =>
        Assert.Equal(expected, UiSteps.Classify(new HookPayload("PostToolUse", tool, string.Empty, "Views/MainWindow.xaml", ".", "s")).ToString());

    [Theory]
    [InlineData("edit_text", """{"path":"App.xaml","dryRun":true}""", "None", "App.xaml")]
    [InlineData("edit_text", """{"edits":[{"path":"A.xaml"},{"path":"B.cs"}]}""", "Edit", "A.xaml")]
    [InlineData("write_text", """{"files":[{"path":"A.xaml"},{"path":"B.xaml.cs"}]}""", "Edit", "B.xaml.cs")]
    [InlineData("write_text", """{"files":[{"path":"ViewModel.cs"},7]}""", "None", "")]
    public void Classify_ABatch_IsAUiEdit_WhenOneOfItsFilesIsAView(string tool, string input, string step, string view)
    {
        var payload = HookPayload.Parse("{\"tool_name\":\"mcp__terse-sharp__" + tool + "\",\"tool_input\":" + input + "}");

        Assert.Equal((step, view), (UiSteps.Classify(payload).ToString(), payload.UiFile));
    }

    [Fact]
    public void ReminderAndInstructions_EndWithTheEvidenceToCollect_AndAreNotLongerThanBefore()
    {
        var reminder = SessionReminder.EditText(string.Empty, string.Empty);

        Assert.EndsWith(BeforeDone, reminder, StringComparison.Ordinal);
        Assert.EndsWith(BeforeDone, McpHost.Instructions, StringComparison.Ordinal);
        Assert.InRange(reminder.Length, 1, 294);
        Assert.InRange(McpHost.Instructions.Length, 1, 588);
    }

    [Fact]
    public void SessionTextAndDenyReason_Recommend_InsteadOfForbidding() =>
        Assert.DoesNotMatch("(?i)never|forbid|do not", GuardPolicy.SessionText + GuardPolicy.DenyReason);

    private static HookPayload Shell(string tool, string command) => new("PreToolUse", tool, command, string.Empty, ".", "session");
}
