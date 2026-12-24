namespace WpfAgentInspector.Server.Tools;

internal static class Text
{
    public const string Diff = "List every changed element too: - removed and + added lines, focus moves included. Opened and closed windows and popups, changed texts and a count are answered without it.";

    public const string App = "Target app: pid, process name or window title. Omit when exactly one WPF app is attached or running.";
    public const string Element = "Element: eN id from an earlier answer, #Name, @AutomationId, TypeName, TypeName#Name, TypeName[n] (0-based), \"exact text\", or app for the Application. Omit for the main window.";
    public const string RequiredElement = "Element: eN id from an earlier answer, #Name, @AutomationId, TypeName, TypeName#Name, TypeName[n] (0-based) or \"exact text\".";
}
