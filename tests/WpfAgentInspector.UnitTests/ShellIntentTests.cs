using WpfAgentInspector.Server.Guard;

namespace WpfAgentInspector.UnitTests;

public sealed class ShellIntentTests
{
    [Theory]
    [InlineData("sudo FOO=1 /usr/bin/Tool.exe a", "tool")]
    [InlineData("timeout 30 ls && (cd src; make)", "ls,cd,make,)")]
    [InlineData("powershell -NoProfile -Command \"dotnet build App.sln | Out-Null\"", "dotnet,out-null")]
    [InlineData("cmd //c \"dir & echo x\"", "dir,echo")]
    [InlineData("python tools/report.py x", "report.py")]
    public void Runs_NamesEveryProgram_ThroughWrappersAndInterpreters(string command, string programs) =>
        Assert.Equal(programs, string.Join(',', ShellIntent.Runs(command, ScriptLanguage.Posix).Select(Program)));

    [Fact]
    public void Runs_APythonScript_IsItsCodeWithoutStringsAndComments()
    {
        var run = Assert.Single(ShellIntent.Runs("python -c \"import re; x = 'secret' # note\"", ScriptLanguage.Posix));

        Assert.Contains("import re; x = ", run.Code, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", run.Code, StringComparison.Ordinal);
        Assert.DoesNotContain("note", run.Code, StringComparison.Ordinal);
    }

    [Fact]
    public void Runs_APowerShellString_IsData_UnlessItIsCalled()
    {
        Assert.Equal(string.Empty, Assert.Single(ShellIntent.Runs("'C:\\VS\\MSBuild.exe'", ScriptLanguage.PowerShell)).Program);
        Assert.Equal("msbuild", Assert.Single(ShellIntent.Runs("& 'C:\\VS\\MSBuild.exe' App.sln", ScriptLanguage.PowerShell)).Program);
    }

    private static string Program(CommandRun run) => run.Program;
}
