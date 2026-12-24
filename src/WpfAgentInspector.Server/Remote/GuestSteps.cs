namespace WpfAgentInspector.Server.Remote;

internal sealed record GuestStep(string Program, IReadOnlyList<string> Arguments, bool MayFail);

internal static class GuestSteps
{
    public const string TaskName = "WpfAgentInspector";

    private const int TaskCommandLimit = 261;
    private const string Netsh = "netsh";
    private const string Schtasks = "schtasks";
    private const string TaskFlag = "/TN";

    private static readonly string[] FirewallRule = ["advfirewall", "firewall"];
    private static readonly string RuleName = "name=" + TaskName;

    public static IReadOnlyList<GuestStep> Install(int port, string definition) =>
    [
        DeleteRule(),
        new(Netsh, [.. FirewallRule, "add", "rule", RuleName, "dir=in", "action=allow", "protocol=TCP", "localport=" + port.ToString(CultureInfo.InvariantCulture), "remoteip=localsubnet", "profile=any"], MayFail: false),
        new(Schtasks, ["/Create", "/F", TaskFlag, TaskName, "/XML", definition], MayFail: false),
        Task("/End", mayFail: true),
        Task("/Run", mayFail: false),
    ];

    public static IReadOnlyList<GuestStep> Remove() =>
    [
        Task("/End", mayFail: true),
        new(Schtasks, ["/Delete", "/F", TaskFlag, TaskName], MayFail: true),
        DeleteRule(),
    ];

    public static string DefinitionFile(string tokenFile) => Path.Combine(Path.GetDirectoryName(tokenFile)!, "logon-task.xml");

    public static GuestTask LogonTask(int port, string tokenFile, string runLevel)
    {
        var host = Environment.ProcessPath ?? "dotnet";
        var tool = Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? Quote(typeof(GuestSteps).Assembly.Location) + " "
            : string.Empty;

        return new(Environment.UserDomainName + "\\" + Environment.UserName, runLevel, host, tool + "serve --http http://0.0.0.0:" + port.ToString(CultureInfo.InvariantCulture) + " --token-file " + Quote(tokenFile));
    }

    public static string ServeCommand(GuestTask task) => Quote(task.Command) + " " + task.Arguments;

    public static string? TooLong(string command) => command.Length <= TaskCommandLimit
        ? null
        : "the logon task command is " + command.Length.ToString(CultureInfo.InvariantCulture) + " characters, schtasks accepts " + TaskCommandLimit.ToString(CultureInfo.InvariantCulture) + ": " + command + "\nremedy: install the tool with dotnet tool install -g (a short shim path), or set WPF_AGENT_INSPECTOR_HOME to a short folder for the token file";

    public static string Render(GuestStep step) => step.Program + " " + string.Join(' ', step.Arguments.Select(static argument => argument.Contains(' ', StringComparison.Ordinal) ? Quote(argument) : argument));

    private static GuestStep DeleteRule() => new(Netsh, [.. FirewallRule, "delete", "rule", RuleName], MayFail: true);

    private static GuestStep Task(string verb, bool mayFail) => new(Schtasks, [verb, TaskFlag, TaskName], mayFail);

    private static string Quote(string value) => "\"" + value + "\"";
}
