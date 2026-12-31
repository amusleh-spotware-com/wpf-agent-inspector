using System.Text.RegularExpressions;

namespace WpfAgentInspector.Server.Guard;

internal enum UiStep
{
    None,
    Edit,
    Build,
    Inspect,
    Script,
}

internal static partial class UiSteps
{
    public static UiStep Classify(HookPayload payload) => payload.Tool switch
    {
        "Edit" or "Write" or "MultiEdit" => Edited(payload),
        var tool when tool.StartsWith("mcp__", StringComparison.Ordinal) => OfMcp(tool, payload),
        var tool => GuardPolicy.ShellOf(tool) is { } shell ? OfShell(payload.Command, shell) : UiStep.None,
    };

    private static UiStep OfMcp(string tool, HookPayload payload) => tool switch
    {
        _ when InspectorStart().IsMatch(tool) => UiStep.Inspect,
        _ when BuildTool().IsMatch(tool) => UiStep.Build,
        _ when WritingTool().IsMatch(tool) => Edited(payload),
        _ => UiStep.None,
    };

    private static UiStep OfShell(string command, ScriptLanguage shell) => command switch
    {
        _ when GuardPolicy.NamesTheScreen(command) && RunsScreenScript(command, shell) => UiStep.Script,
        _ when BuildName().IsMatch(command) && ShellIntent.BuildsAProject(command, shell) => UiStep.Build,
        _ => UiStep.None,
    };

    private static bool RunsScreenScript(string command, ScriptLanguage shell) =>
        ShellIntent.UsesTheScreen(command, shell) || HandedScript.UsesTheScreen(command, shell);

    private static UiStep Edited(HookPayload payload) =>
        payload is { DryRun: false, UiFile.Length: > 0 } ? UiStep.Edit : UiStep.None;

    [GeneratedRegex(@"\bdotnet(\.exe)?\s+(build|run|watch)\b|\bmsbuild\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BuildName();

    [GeneratedRegex(@"__(re)?build(_(project|solution|start|app))*\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BuildTool();

    [GeneratedRegex(@"wpf-agent-inspector[^_]*__(launch|attach)\z", RegexOptions.CultureInvariant)]
    private static partial Regex InspectorStart();

    [GeneratedRegex(@"__([^_]+_)*(edit|write|set|add|remove|replace)(_[^_]+)*\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WritingTool();
}
