using System.Text.RegularExpressions;

namespace WpfAgentInspector.Server.Guard;

internal enum GuardAction
{
    Allow,
    Deny,
    Context,
}

internal readonly record struct GuardVerdict(GuardAction Action, string Text)
{
    public static GuardVerdict Allowed => new(GuardAction.Allow, string.Empty);
}

internal static partial class GuardPolicy
{
    public const string DenyReason =
        "WpfAgentInspector guard: WpfAgentInspector replaces screen captures and UI-automation scripts for WPF apps - they guess from pixels, WpfAgentInspector reads the live app. " +
        "Use the wpf-agent-inspector MCP tools instead: screenshot (PNG of any element), get_tree / find_elements (structure), get_properties / get_property / get_layout (exact values and their source), " +
        "binding_errors, interact / send_input (input). Start with launch path=<built exe> or attach app=<name>. Do not retry this command in Bash or PowerShell in any spelling.";

    public const string NudgeText =
        "WPF UI changed. Verify it in the running app with the wpf-agent-inspector MCP tools before saying it works: launch path=<built exe> (or attach app=<name>), then get_tree / find_elements, " +
        "get_properties, binding_errors, and screenshot for visuals. Never screen captures or UI-automation scripts.";

    public const string SessionText =
        "This workspace contains WPF projects and the wpf-agent-inspector MCP server is installed. Check WPF UI work against the live app with its tools " +
        "(launch / attach, get_tree, find_elements, get_properties, binding_errors, get_styles, screenshot, interact, send_input, wait_for) - never with screen captures or UI-automation scripts. " +
        "Load the wpf-agent-inspector skill for the full tool guide.";

    public static GuardVerdict PreToolUse(HookPayload payload, bool wpfContext) =>
        wpfContext && IsReplaced(payload) ? new GuardVerdict(GuardAction.Deny, DenyReason) : GuardVerdict.Allowed;

    public static GuardVerdict PostToolUse(HookPayload payload, bool wpfContext) =>
        wpfContext && ChangesUi(payload) ? new GuardVerdict(GuardAction.Context, NudgeText) : GuardVerdict.Allowed;

    public static GuardVerdict SessionStart(bool wpfContext) =>
        wpfContext ? new GuardVerdict(GuardAction.Context, SessionText) : GuardVerdict.Allowed;

    public static bool IsReplaced(HookPayload payload) => payload.Tool switch
    {
        "Bash" or "PowerShell" => !Exempt().IsMatch(payload.Command) && ScreenCommand().IsMatch(payload.Command),
        var tool when tool.StartsWith("mcp__", StringComparison.Ordinal) => IsScreenTool(tool),
        _ => false,
    };

    public static bool ChangesUi(HookPayload payload) => payload.Tool switch
    {
        "Bash" or "PowerShell" => BuildCommand().IsMatch(payload.Command),
        "Edit" or "Write" or "MultiEdit" => IsUiFile(payload.FilePath),
        var tool when tool.StartsWith("mcp__", StringComparison.Ordinal) => IsUiFile(payload.FilePath),
        _ => false,
    };

    private static bool IsScreenTool(string tool) =>
        !tool.Contains("chrome", StringComparison.OrdinalIgnoreCase)
        && !tool.Contains("wpf-agent-inspector", StringComparison.OrdinalIgnoreCase)
        && ScreenTool().IsMatch(tool);

    private static bool IsUiFile(string path) =>
        path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".xaml.cs", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"CopyFromScreen|PrintWindow|savescreenshot|(Take|Get|Capture)-?Screen(shot)?\b|screenshot\.(ps1|py)\b|ImageGrab|pyautogui|\bscrot\b|snippingtool|System\.Windows\.Automation|UIAutomationClient|AutomationElement|pywinauto|FlaUI|\binspect\.exe|WinAppDriver|\bimport\s+uiautomation\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScreenCommand();

    [GeneratedRegex(@"(^|__)(screenshot|computer|capture_screen|take_screenshot)$|computer[-_]use|__cua|cua[-_]driver", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScreenTool();

    [GeneratedRegex(@"^\s*(git|gh|dotnet\s+(test|add|remove|restore|pack|nuget|tool|new))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Exempt();

    [GeneratedRegex(@"\bdotnet\s+(build|run|watch)\b|\bmsbuild\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BuildCommand();
}
