namespace WpfAgentInspector.Server.Tools;

internal static class Text
{
    public const string Diff = "Also answer what changed in the window's tree: + added and - removed element lines.";

    public const string App = "Target app: pid, process name or window title. Omit when exactly one WPF app is attached or running.";
    public const string Element = "Element: eN id from an earlier answer, #Name, @AutomationId, TypeName, TypeName#Name, TypeName[n] (0-based), \"exact text\", or app for the Application. Omit for the main window.";
    public const string RequiredElement = "Element: eN id from an earlier answer, #Name, @AutomationId, TypeName, TypeName#Name, TypeName[n] (0-based) or \"exact text\".";
}
