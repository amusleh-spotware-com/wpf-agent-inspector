using System.Text.RegularExpressions;

namespace WpfAgentInspector.Server.Guard;

internal static partial class HandedScript
{
    public static bool UsesTheScreen(string command, ScriptLanguage language) =>
        ShellIntent.Runs(command, language).Any(static run => RunsWhatItIsGiven(run.Program) && run.Arguments.Any(IsScreenCode));

    public static bool IsScriptFile(string program) => ScriptFile().IsMatch(program);

    private static bool RunsWhatItIsGiven(string program) =>
        program is "ssh" or "vmrun" or "psexec" or "psexec64" || IsScriptFile(program);

    private static bool IsScreenCode(string argument) =>
        GuardPolicy.NamesTheScreen(argument) && ShellIntent.UsesTheScreen(argument, ScriptLanguage.PowerShell);

    [GeneratedRegex(@"\.(ps1|py|sh|cmd|bat)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScriptFile();
}

internal static class ShellVariables
{
    public static IReadOnlyList<ShellCommand> Filled(IReadOnlyList<ShellCommand> commands)
    {
        var values = Literals(commands);

        return values.Count is 0
            ? commands
            : [.. commands.Select(command => command with { Words = [.. command.Words.Select(word => Fill(word, values))] })];
    }

    private static Dictionary<string, string> Literals(IReadOnlyList<ShellCommand> commands)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, value) in commands.Zip(commands.Skip(1)))
        {
            if (name.Words is [{ Bare: ['$', _, ..] variable }] && value is { Called: false, Words: [{ Bare: "", Text: var text }] })
                values[variable] = text;
        }

        return values;
    }

    private static ShellWord Fill(ShellWord word, Dictionary<string, string> values) =>
        values.TryGetValue(word.Text, out var text) ? new ShellWord(text, string.Empty) : word;
}
