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
        "WpfAgentInspector strict guard: this command captures the screen or drives a UI by script. For a WPF app the wpf-agent-inspector MCP tools answer from the live app: " +
        "screenshot (PNG of any element), get_tree / find_elements (structure), get_properties / get_property / get_layout (exact values and their source), " +
        "binding_errors, interact / send_input (input). Start with launch path=<built exe> or attach app=<name>. The user chose this mode; wpf-agent-inspector install --guard returns to reminders only.";

    public const string SessionText =
        "This workspace contains WPF projects and the wpf-agent-inspector MCP server is installed. Prefer its tools for checking WPF UI work in the live app " +
        "(launch / attach, get_tree, find_elements, get_properties, binding_errors, get_styles, screenshot, interact, send_input, wait_for): they read exact values where a picture is guessed. " +
        "Load the wpf-agent-inspector skill for the full guide.";

    public static GuardVerdict PreToolUse(HookPayload payload, bool wpfContext) =>
        wpfContext && IsReplaced(payload) ? new GuardVerdict(GuardAction.Deny, DenyReason) : GuardVerdict.Allowed;

    public static GuardVerdict SessionStart(bool wpfContext) =>
        wpfContext ? new GuardVerdict(GuardAction.Context, SessionText) : GuardVerdict.Allowed;

    public static bool IsReplaced(HookPayload payload) =>
        ShellOf(payload.Tool) is { } shell && NamesTheScreen(payload.Command) && ShellIntent.UsesTheScreen(payload.Command, shell);

    public static bool NamesTheScreen(string command) => ScreenName().IsMatch(command);

    public static ScriptLanguage? ShellOf(string tool) => tool switch
    {
        "Bash" => ScriptLanguage.Posix,
        "PowerShell" => ScriptLanguage.PowerShell,
        _ => null,
    };

    [GeneratedRegex(@"CopyFromScreen|PrintWindow|savescreenshot|(Take|Get|Capture)-?Screen(shot)?\b|screenshot\.(ps1|py)\b|ImageGrab|pyautogui|\bscrot\b|snippingtool|System\.Windows\.Automation|UIAutomationClient|AutomationElement|pywinauto|FlaUI|\binspect\.exe|WinAppDriver|\bimport\s+uiautomation\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScreenName();
}
