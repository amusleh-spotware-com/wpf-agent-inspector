using WpfAgentInspector.Server.Guard;

namespace WpfAgentInspector.UnitTests;

public sealed class ShellScannerTests
{
    [Fact]
    public void Commands_SplitAtOperators_AndKeepQuotedTextInOneWord()
    {
        var commands = ShellScanner.Commands("cd src && echo \"a; b\" > out.txt | tee log.txt", ScriptLanguage.Posix);

        Assert.Equal(["cd src", "echo a; b", "tee log.txt"], commands.Select(Text));
        Assert.Equal(new ShellWord("a; b", string.Empty), commands[1].Words[1]);
    }

    [Fact]
    public void Commands_AHeredocBody_IsTheInputOfItsCommand_NotCommands()
    {
        var commands = ShellScanner.Commands("python - <<'EOF' > out.txt\nprint(1)\ndotnet build\nEOF\nls", ScriptLanguage.Posix);

        Assert.Equal(["python -", "ls"], commands.Select(Text));
        Assert.Equal("print(1)\ndotnet build\n", commands[0].Input);
    }

    [Fact]
    public void Commands_AHeredocInsideAQuotedSubstitution_IsSkippedWithItsQuotes()
    {
        var commands = ShellScanner.Commands("git commit -m \"$(cat <<'EOF'\nsay \"it\ndotnet build\nEOF\n)\" && git push", ScriptLanguage.Posix);

        Assert.Equal(["git commit -m $(cat )", "git push"], commands.Select(Text));
    }

    [Fact]
    public void Commands_APowerShellHereString_IsOneQuotedWord_AndAnAssignmentEndsTheCommand()
    {
        var commands = ShellScanner.Commands("$text = @'\nit's; text\n'@\nGet-Date # don't stop\nls", ScriptLanguage.PowerShell);

        Assert.Equal(["$text", "\nit's; text", "Get-Date", "ls"], commands.Select(Text));
    }

    private static string Text(ShellCommand command) => string.Join(' ', command.Words.Select(static word => word.Text));
}
