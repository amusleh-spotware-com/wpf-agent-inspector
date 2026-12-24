using System.Reflection;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Agent.Hosting;

internal static class AgentErrors
{
    private const string InternalCode = "Internal";

    public static AgentException Missing(string name) =>
        new("InvalidArgument", "the '" + name + "' argument is required", "pass " + name + "=...");

    public static AgentException Invalid(string name, string value, string expected) =>
        new("InvalidArgument", "'" + value + "' is not " + expected + " for " + name, "pass " + expected + " for " + name);

    public static AgentException UnknownCommand(string command, IEnumerable<string> known) =>
        new("UnknownCommand", "the agent has no command '" + command + "'", "the agent knows: " + string.Join(", ", known.OrderBy(static name => name, StringComparer.Ordinal)) + " - an older agent may be loaded; restart the app to load the current one");

    public static AgentException ElementNotFound(string selector, IReadOnlyList<string> closest) =>
        closest.Count is 0
            ? ElementNotFound(selector)
            : new("ElementNotFound", "no element matches '" + selector + "'; closest:\n" + string.Join("\n", closest), "use one of the eN ids above, or call find_elements query=<word> to search names, automation ids and texts");

    public static AgentException ElementNotFound(string selector) =>
        new("ElementNotFound", "no element matches '" + selector + "'", "call find_elements or get_tree to list candidates; selectors are eN, #Name, @AutomationId, Type, Type#Name, Type[n] or \"text\"");

    public static AgentException ElementGone(string selector) =>
        new("ElementGone", "element " + selector + " no longer exists - it was garbage collected or the window closed", "call get_tree or find_elements again for a fresh id");

    public static AgentException Ambiguous(string selector, IEnumerable<string> candidates, int total)
    {
        var shown = candidates.ToList();
        var hidden = total - shown.Count;

        return new("AmbiguousElement", "'" + selector + "' matches " + total.ToString(CultureInfo.InvariantCulture) + " elements:\n" + string.Join("\n", shown) + (hidden > 0 ? "\n+" + hidden.ToString(CultureInfo.InvariantCulture) + " more not shown" : string.Empty), "pass one of the eN ids, or narrow with Type#Name, @AutomationId or Type[n]");
    }

    public static AgentException NoWindow() =>
        new("NoWindow", "the app shows no WPF window yet", "wait for its main window - wait_for element=Window - then retry");

    public static AgentException DispatcherGone() =>
        new("DispatcherGone", "the element's UI thread has shut down", "call get_tree again; the window that owned it is closed");

    public static AgentException UiBusy() =>
        new("UiThreadBusy", "the UI thread did not answer within 10 s - it is blocked, busy or showing a modal loop", "retry, or close the modal dialog; long work on the UI thread blocks inspection");

    public static AgentException PropertyNotFound(string target, string name) =>
        new("PropertyNotFound", target + " has no property '" + name + "'", "call get_properties with all=true and filter= to see its property names");

    public static AgentException Unsupported(string message, string remedy) => new("Unsupported", message, remedy);

    public static AgentException Failed(string message, string remedy) => new("OperationFailed", message, remedy);

    public static AgentException From(Exception exception) => Unwrap(exception) switch
    {
        AgentException agent => agent,
        TimeoutException => UiBusy(),
        OperationCanceledException => new("Cancelled", "the request was cancelled", "retry the call"),
        var other => new(InternalCode, other.GetType().Name + ": " + other.Message + Frame(other), "report it at https://github.com/amusleh-spotware-com/wpf-agent-inspector/issues with the call that produced it"),
    };

    public static AgentException From(Exception exception, AgentRequest request)
    {
        var error = From(exception);

        return error.Code is InternalCode
            ? new(InternalCode, request.Command + " failed: " + error.Message + CallArguments.Render(request.Arguments), error.Remedy)
            : error;
    }

    private static string Frame(Exception exception) =>
        exception.StackTrace?.Split('\n').Select(static line => line.Trim()).FirstOrDefault(static line => line.StartsWith("at WpfAgentInspector", StringComparison.Ordinal)) is { } frame
            ? " " + frame
            : string.Empty;

    private static Exception Unwrap(Exception exception) => exception switch
    {
        TargetInvocationException { InnerException: { } inner } => Unwrap(inner),
        AggregateException { InnerExceptions.Count: 1 } aggregate => Unwrap(aggregate.InnerExceptions[0]),
        _ => exception,
    };
}
