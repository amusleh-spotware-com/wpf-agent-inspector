using System.Xml.Linq;

namespace WpfAgentInspector.Server.Remote;

internal sealed record GuestTask(string User, string RunLevel, string Command, string Arguments);

internal static class GuestTaskXml
{
    private const string PrincipalId = "Author";

    private static readonly XNamespace Schema = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    public static string Render(GuestTask task)
    {
        var document = new XDocument(
            new XDeclaration("1.0", "UTF-16", null),
            Element("Task", new XAttribute("version", "1.2"), Triggers(task.User), Principals(task), Settings(), Actions(task)));

        return document.Declaration + Environment.NewLine + document;
    }

    public static Task WriteAsync(string path, GuestTask task, CancellationToken cancellationToken) =>
        File.WriteAllTextAsync(path, Render(task), Encoding.Unicode, cancellationToken);

    private static XElement Triggers(string user) =>
        Element(
            "Triggers",
            Element("LogonTrigger", Element("Enabled", true), Element("UserId", user)),
            Element("TimeTrigger", Element("Enabled", true), Element("StartBoundary", "2020-01-01T00:00:00"), Element("Repetition", Element("Interval", "PT1M"), Element("StopAtDurationEnd", false))));

    private static XElement Principals(GuestTask task) =>
        Element("Principals", Element("Principal", new XAttribute("id", PrincipalId), Element("UserId", task.User), Element("LogonType", "InteractiveToken"), Element("RunLevel", RunLevel(task.RunLevel))));

    private static XElement Settings() =>
        Element(
            "Settings",
            Element("RestartOnFailure", Element("Interval", "PT1M"), Element("Count", 10)),
            Element("MultipleInstancesPolicy", "IgnoreNew"),
            Element("DisallowStartIfOnBatteries", false),
            Element("StopIfGoingOnBatteries", false),
            Element("ExecutionTimeLimit", "PT0S"));

    private static XElement Actions(GuestTask task) =>
        Element("Actions", new XAttribute("Context", PrincipalId), Element("Exec", Element("Command", task.Command), Element("Arguments", task.Arguments)));

    private static string RunLevel(string level) => level.ToUpperInvariant() switch
    {
        "HIGHEST" => "HighestAvailable",
        "LIMITED" => "LeastPrivilege",
        _ => throw new ServerException("InvalidArgument", "'" + level + "' is not a run level", "pass --run-level highest or --run-level limited"),
    };

    private static XElement Element(string name, params object[] content) => new(Schema + name, content);
}
