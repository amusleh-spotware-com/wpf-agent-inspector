namespace WpfAgentInspector.Server;

internal sealed class ServerException(string code, string message, string remedy) : Exception(message)
{
    public string Code { get; } = code;

    public string Remedy { get; } = remedy;

    public string Render() => "ERROR " + Code + ": " + Message + "\nremedy: " + Remedy;
}

internal static class ServerErrors
{
    public const string LostCode = "AgentLost";

    public static ServerException NoApp() =>
        new("NoApp", "no WPF app is running in this session", "start the app, or call launch path=<exe> to start it with WpfAgentInspector attached");

    public static ServerException AppNotFound(string app, IEnumerable<string> running) =>
        new("AppNotFound", "no running WPF app matches '" + app + "'", "running WPF apps: " + Listed(running) + " - pass app= as a pid, process name or window title");

    public static ServerException AmbiguousApp(string? app, IEnumerable<string> candidates) =>
        new("AmbiguousApp", (app is null ? "several WPF apps are running" : "'" + app + "' matches several WPF apps") + ": " + Listed(candidates), "pass app= as one of the pids");

    public static ServerException AttachFailed(string message, string remedy) => new("AttachFailed", message, remedy);

    public static ServerException NotWpf(Sessions.TargetProcess target) =>
        new("NotWpf", "pid " + target.Summary + " (" + target.RuntimeText + ") has not loaded WPF, so there is nothing to inspect", "attach to a WPF app - list_apps lists them - or launch the app with launch path=<exe>");

    public static ServerException AgentLost(int processId) =>
        new(LostCode, "the connection to pid " + processId.ToString(CultureInfo.InvariantCulture) + " closed - the app exited or its agent stopped", "call list_apps, then attach again");

    public static ServerException OverwritesBaseline(string path) =>
        new("InvalidArgument", "path= and compare= are the same file, so the baseline '" + path + "' would be overwritten", "pass another path=, or drop it to get the picture back");

    public static ServerException Launch(string message, string remedy) => new("LaunchFailed", message, remedy);

    public static ServerException AppExited(int processId, int exitCode, string output) =>
        new("AppExited", string.Create(CultureInfo.InvariantCulture, $"pid {processId} exited with exit code {exitCode} during startup") + (output.Length is 0 ? " and wrote nothing to stdout or stderr" : "; its last output:\n" + output), "fix the app's own startup failure - its output above, or its log file - then launch again");

    private static string Listed(IEnumerable<string> values) =>
        string.Join("; ", values) is { Length: > 0 } text ? text : "none";
}
