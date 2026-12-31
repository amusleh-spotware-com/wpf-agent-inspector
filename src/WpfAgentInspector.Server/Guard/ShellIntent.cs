using System.Text.RegularExpressions;

namespace WpfAgentInspector.Server.Guard;

internal readonly record struct CommandRun(string Program, string Code, IReadOnlyList<string> Arguments);

internal static partial class ShellIntent
{
    private const int DeepestScript = 3;

    private static readonly string[] Wrappers =
        ["sudo", "env", "time", "timeout", "nohup", "exec", "xargs", "call", ".", "start", "start-process", "if", "then", "else", "do", "while", "!"];

    private static readonly string[] CodeLoaders = ["add-type", "new-object", "nircmd", "nircmdc"];
    private static readonly string[] BuildVerbs = ["build", "run", "watch", "msbuild"];

    private static readonly Dictionary<string, ScriptLanguage> Interpreters = new(StringComparer.Ordinal)
    {
        ["python"] = ScriptLanguage.Python,
        ["python3"] = ScriptLanguage.Python,
        ["py"] = ScriptLanguage.Python,
        ["powershell"] = ScriptLanguage.PowerShell,
        ["pwsh"] = ScriptLanguage.PowerShell,
        ["cmd"] = ScriptLanguage.PowerShell,
        ["bash"] = ScriptLanguage.Posix,
        ["sh"] = ScriptLanguage.Posix,
    };

    private static readonly Dictionary<ScriptLanguage, string[]> ScriptFlags = new()
    {
        [ScriptLanguage.Python] = ["-c"],
        [ScriptLanguage.Posix] = ["-c", "-lc"],
        [ScriptLanguage.PowerShell] = ["-c", "-command", "-f", "-file", "/c", "//c", "/k"],
    };

    public static bool UsesTheScreen(string command, ScriptLanguage language) =>
        Runs(command, language).Any(static run => ScreenProgram().IsMatch(run.Program) || ScreenCode().IsMatch(run.Code));

    public static bool BuildsAProject(string command, ScriptLanguage language) =>
        Runs(command, language).Any(static run => run.Program is "msbuild" || (run is { Program: "dotnet", Arguments: [var verb, ..] } && BuildVerbs.Contains(verb)));

    public static IEnumerable<CommandRun> Runs(string source, ScriptLanguage language, int depth = 0) =>
        depth > DeepestScript ? [] : Commands(source, language).SelectMany(command => Expand(command, language, depth));

    private static IReadOnlyList<ShellCommand> Commands(string source, ScriptLanguage language) =>
        language is ScriptLanguage.PowerShell ? ShellVariables.Filled(ShellScanner.Commands(source, language)) : ShellScanner.Commands(source, language);

    private static IEnumerable<CommandRun> Expand(ShellCommand command, ScriptLanguage language, int depth)
    {
        List<ShellWord> words = [.. command.Words.SkipWhile(static word => PrecedesTheProgram(word.Text))];

        if (words is [])
            return [];

        return language is ScriptLanguage.PowerShell && !IsLaunch(command, words)
            ? [new CommandRun(string.Empty, Expression(words), [])]
            : Launch(words, command.Input, depth);
    }

    private static bool PrecedesTheProgram(string word) =>
        Wrappers.Contains(word, StringComparer.OrdinalIgnoreCase) || BeforeProgram().IsMatch(word);

    private static bool IsLaunch(ShellCommand command, List<ShellWord> words) => words[0].Bare switch
    {
        ['$' or '[' or ')', ..] => false,
        [] => command.Called || words.Count < command.Words.Count,
        _ => true,
    };

    private static string Expression(List<ShellWord> words) => words[0].Bare is [')', ..] ? words[0].Bare : Bare(words);

    private static IEnumerable<CommandRun> Launch(List<ShellWord> words, string input, int depth)
    {
        var program = Name(words[0].Text);
        List<string> arguments = [.. words.Skip(1).Select(static word => word.Text)];

        return Interpreters.TryGetValue(program, out var language)
            ? Script(language, arguments, input, depth)
            : [new CommandRun(program, CodeLoaders.Contains(program) ? Bare(words.Skip(1)) : string.Empty, arguments)];
    }

    private static IEnumerable<CommandRun> Script(ScriptLanguage language, List<string> arguments, string input, int depth)
    {
        var flag = arguments.FindIndex(argument => ScriptFlags[language].Contains(argument, StringComparer.OrdinalIgnoreCase));
        List<string> rest = [.. flag < 0 ? arguments.SkipWhile(static argument => argument.StartsWith('-')) : arguments.Skip(flag + 1)];
        var script = language is ScriptLanguage.PowerShell ? string.Join(' ', rest) : rest.FirstOrDefault(string.Empty);
        var fromInput = script is "" or "-";
        var code = fromInput ? input : script;

        return (language, fromInput || flag >= 0) switch
        {
            (ScriptLanguage.Python, true) => [new CommandRun(string.Empty, PythonData().Replace(code, " "), [])],
            (ScriptLanguage.Python, false) => [ScriptFile(rest)],
            _ when !fromInput && NamesAFile(arguments, flag) && HandedScript.IsScriptFile(rest[0]) => [ScriptFile(rest), .. Runs(code, language, depth + 1)],
            _ => Runs(code, language, depth + 1),
        };
    }

    private static bool NamesAFile(List<string> arguments, int flag) => flag < 0 || arguments[flag].ToUpperInvariant() is "-F" or "-FILE";

    private static CommandRun ScriptFile(List<string> words) => new(Name(words[0]), string.Empty, [.. words.Skip(1)]);

    private static string Bare(IEnumerable<ShellWord> words) => string.Join(' ', words.Select(static word => word.Bare));

    private static string Name(string program)
    {
        var file = Path.GetFileName(program).ToLowerInvariant();

        return file.EndsWith(".exe", StringComparison.Ordinal) ? file[..^4] : file;
    }

    [GeneratedRegex(@"^(-.*|\d+[smh]?|[A-Za-z_]\w*=.*)?\z", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex BeforeProgram();

    [GeneratedRegex(@"^(scrot|snippingtool|inspect|winappdriver|(take|get|capture)-?screen(shot)?|((take|get|capture)[-_]?)?screenshot\.(ps1|py))\z", RegexOptions.CultureInvariant)]
    private static partial Regex ScreenProgram();

    [GeneratedRegex(@"CopyFromScreen|PrintWindow|savescreenshot|ImageGrab|pyautogui|System\.Windows\.Automation|UIAutomationClient|AutomationElement|pywinauto|\bFlaUI\.|WinAppDriver|\bimport\s+uiautomation\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScreenCode();

    [GeneratedRegex(@"""""""[\s\S]*?""""""|'''[\s\S]*?'''|""(\\.|[^""\\\n])*""|'(\\.|[^'\\\n])*'|#[^\n]*", RegexOptions.CultureInvariant)]
    private static partial Regex PythonData();
}
