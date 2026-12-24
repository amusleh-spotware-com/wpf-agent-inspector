using System.IO;
using System.Xml.Linq;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Remote;

namespace WpfAgentInspector.UnitTests;

public sealed class GuestTaskXmlTests
{
    private const string Arguments = "\"C:\\a & <b>\\wpf-agent-inspector.dll\" serve --http http://0.0.0.0:5590 --token-file \"C:\\t\\remote.token\"";

    private static readonly XNamespace Schema = "http://schemas.microsoft.com/windows/2004/02/mit/task";
    private static readonly GuestTask Guest = new(@"VM\Jo & Co", "highest", @"C:\Program Files\dotnet\dotnet.exe", Arguments);

    [Fact]
    public void Render_DeclaresUtf16AndTheTaskSchema()
    {
        var xml = GuestTaskXml.Render(Guest);
        var root = XDocument.Parse(xml).Root!;

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-16\"?>", xml, StringComparison.Ordinal);
        Assert.Equal(Schema + "Task", root.Name);
        Assert.Equal("1.2", root.Attribute("version")?.Value);
        Assert.Equal(["Triggers", "Principals", "Settings", "Actions"], Names(root));
    }

    [Fact]
    public void Render_Settings_RestartAFailedStartAndNeverStopARunningServer()
    {
        var settings = Part("Settings");
        var restart = settings.Element(Schema + "RestartOnFailure")!;

        Assert.Equal(["RestartOnFailure", "MultipleInstancesPolicy", "DisallowStartIfOnBatteries", "StopIfGoingOnBatteries", "ExecutionTimeLimit"], Names(settings));
        Assert.Equal(["Interval", "Count"], Names(restart));
        Assert.Equal(["PT1M", "10"], Values(restart));
        Assert.Equal(["IgnoreNew", "false", "false", "PT0S"], Values(settings).Skip(1));
    }

    [Fact]
    public void Render_TriggersAtTheUsersLogonInTheirInteractiveSession()
    {
        var trigger = Part("Triggers").Elements().First();
        var principal = Assert.Single(Part("Principals").Elements());

        Assert.Equal(Schema + "LogonTrigger", trigger.Name);
        Assert.Equal(["Enabled", "UserId"], Names(trigger));
        Assert.Equal(["true", Guest.User], Values(trigger));
        Assert.Equal(["UserId", "LogonType", "RunLevel"], Names(principal));
        Assert.Equal([Guest.User, "InteractiveToken", "HighestAvailable"], Values(principal));
        Assert.Equal(principal.Attribute("id")?.Value, Part("Actions").Attribute("Context")?.Value);
    }

    [Fact]
    public void Render_StartsAStoppedServerAgainEveryMinute()
    {
        var triggers = Part("Triggers");
        var timer = triggers.Elements().Last();

        Assert.Equal(["LogonTrigger", "TimeTrigger"], Names(triggers));
        Assert.Equal(["Enabled", "StartBoundary", "Repetition"], Names(timer));
        Assert.Equal(["PT1M", "false"], Values(timer.Element(Schema + "Repetition")!));
    }

    [Fact]
    public void Render_EscapesTheCommandAndReadsBackTheSameText()
    {
        var action = Assert.Single(Part("Actions").Elements());

        Assert.Equal(Schema + "Exec", action.Name);
        Assert.Equal(["Command", "Arguments"], Names(action));
        Assert.Equal([Guest.Command, Arguments], Values(action));
        Assert.Contains(@"C:\a &amp; &lt;b&gt;\wpf-agent-inspector.dll", GuestTaskXml.Render(Guest), StringComparison.Ordinal);
    }

    [Fact]
    public void Render_TakesBothRunLevelsInAnyCase_AndRefusesAnother()
    {
        var refused = Assert.Throws<ServerException>(static () => GuestTaskXml.Render(Guest with { RunLevel = "admin" }));

        Assert.Contains("<RunLevel>LeastPrivilege</RunLevel>", GuestTaskXml.Render(Guest with { RunLevel = "Limited" }), StringComparison.Ordinal);
        Assert.Contains("<RunLevel>HighestAvailable</RunLevel>", GuestTaskXml.Render(Guest with { RunLevel = "HIGHEST" }), StringComparison.Ordinal);
        Assert.Equal("InvalidArgument", refused.Code);
        Assert.Equal("'admin' is not a run level", refused.Message);
    }

    [Fact]
    public async Task WriteAsync_WritesUtf16WithItsByteOrderMark()
    {
        var file = Path.Combine(Directory.CreateTempSubdirectory("wai-task-").FullName, "logon-task.xml");

        await GuestTaskXml.WriteAsync(file, Guest, TestContext.Current.CancellationToken);

        var bytes = await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);

        Assert.Equal((byte[])[0xFF, 0xFE, 0x3C, 0x00], bytes[..4]);
        Assert.Equal(Schema + "Task", XDocument.Load(file).Root!.Name);
    }

    private static XElement Part(string name) => XDocument.Parse(GuestTaskXml.Render(Guest)).Root!.Element(Schema + name)!;

    private static IEnumerable<string> Names(XElement parent) => parent.Elements().Select(static child => child.Name.LocalName);

    private static IEnumerable<string> Values(XElement parent) => parent.Elements().Select(static child => child.Value);
}
