using System.Text.Json;
using WpfAgentInspector.Server;

namespace WpfAgentInspector.UnitTests;

public sealed class ArgumentCheckTests
{
    private const string WaitFor = "wait_for";

    private static readonly JsonElement WaitForSchema = JsonElement.Parse("{\"type\":\"object\",\"properties\":{\"element\":{},\"app\":{},\"property\":{},\"equals\":{},\"gone\":{},\"timeoutMs\":{}}}");

    [Fact]
    public void Unknown_AMisspeltConditionArgument_IsRefusedNamingTheArgumentsTheToolTakes()
    {
        var arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["element"] = Json("\"#Tab\""), ["property"] = Json("\"IsSelected\""), ["value"] = Json("\"True\"") };

        var refusal = ArgumentCheck.Unknown(WaitFor, WaitForSchema, arguments);

        Assert.Equal("ERROR InvalidArgument: wait_for takes no argument 'value' - it takes element, app, property, equals, gone, timeoutMs\nremedy: rename the argument; an unknown one is never silently ignored, because the call would answer as if it were not there", refusal);
    }

    [Fact]
    public void Unknown_AnArgumentToAToolThatTakesNone_SaysItTakesNoArguments()
    {
        var refusal = ArgumentCheck.Unknown("list_apps", Json("{\"type\":\"object\",\"properties\":{}}"), new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["app"] = Json("\"\"") });

        Assert.StartsWith("ERROR InvalidArgument: list_apps takes no argument 'app' - it takes no arguments\n", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_OnlyKnownArguments_IsNull()
    {
        var arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["element"] = Json("\"#Tab\""), ["equals"] = Json("\"True\"") };

        Assert.Null(ArgumentCheck.Unknown(WaitFor, WaitForSchema, arguments));
        Assert.Null(ArgumentCheck.Unknown(WaitFor, WaitForSchema, null));
    }

    private static JsonElement Json(string text) => JsonElement.Parse(text);
}
