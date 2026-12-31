using System.IO;
using WpfAgentInspector.Server.Guard;
using WpfAgentInspector.Server.Install;

namespace WpfAgentInspector.UnitTests;

public sealed class GuestScriptTests
{
    [Theory]
    [InlineData("Bash", "pwsh -NoProfile -File \"C:/lab/ui-lab.ps1\" interactive -CommandText '$g.CopyFromScreen(0,0,0,0,$s)'", true)]
    [InlineData("Bash", "python tools/vm.py run \"powershell -Command \\$g.CopyFromScreen(0,0,0,0)\"", true)]
    [InlineData("Bash", "ssh vm \"python -c 'import pyautogui'\"", true)]
    [InlineData("PowerShell", "$u='C:\\lab\\ui-lab.ps1'\n$c=@'\nAdd-Type -AssemblyName System.Drawing\n$g.CopyFromScreen(0,0,0,0,$s)\n'@\n& $u interactive -CommandText $c", true)]
    [InlineData("PowerShell", "$c=@'\n$g.CopyFromScreen(0,0,0,0,$s)\n'@\nSet-Content shot.ps1 $c", false)]
    [InlineData("Bash", "grep -n '$g.CopyFromScreen(' notes.md", false)]
    [InlineData("Bash", "python tools/vm.py run \"git commit -m 'add CopyFromScreen'\"", false)]
    public void UsesTheScreen_WhenARunnerIsHandedCaptureCode(string tool, string command, bool expected)
    {
        var language = tool is "Bash" ? ScriptLanguage.Posix : ScriptLanguage.PowerShell;

        Assert.Equal(expected, HandedScript.UsesTheScreen(command, language));
        Assert.Equal(expected ? UiStep.Script : UiStep.None, UiSteps.Classify(new HookPayload("PostToolUse", tool, command, string.Empty, ".", "s")));
    }

    [Fact]
    public void Filled_ReplacesAPowerShellVariableByItsLiteral_AndKeepsAComputedOne()
    {
        var commands = ShellVariables.Filled(ShellScanner.Commands("$a = 'x y'\n$b = Get-Date\ntool $a $b", ScriptLanguage.PowerShell));

        Assert.Equal(["tool", "x y", "$b"], commands[^1].Words.Select(static word => word.Text));
    }

    [Fact]
    public async Task Registered_ListsOnlyTheRemoteInspectorEntries()
    {
        var config = Path.Combine(Directory.CreateTempSubdirectory("wpf-agent-inspector-vm-").FullName, "config.json");

        await File.WriteAllTextAsync(config, """{"mcpServers":{"wpf-agent-inspector":{"command":"wpf-agent-inspector"},"other":{"url":"http://x"},"wpf-agent-inspector-vm":{"url":"http://10.0.0.5:5590/mcp"}}}""", TestContext.Current.CancellationToken);

        var servers = await VmServers.RegisteredAsync([new("claude-code", config)], TestContext.Current.CancellationToken);

        Assert.Equal([new VmServer("wpf-agent-inspector-vm", "http://10.0.0.5:5590/mcp", "claude-code")], servers);
        Assert.Equal(["vm server wpf-agent-inspector-vm registered with claude-code  http://10.0.0.5:5590/mcp"], VmServers.Describe(servers));
        Assert.EndsWith("App in a VM: call them on the wpf-agent-inspector-vm server.", SessionReminder.ScriptText(servers), StringComparison.Ordinal);
        Assert.EndsWith("App in a VM: call them on that VM's inspector server if this session has one; none named wpf-agent-inspector* is in Claude Code's user settings - " + VmServers.Setup + ".", SessionReminder.ScriptText([]), StringComparison.Ordinal);
    }
}
