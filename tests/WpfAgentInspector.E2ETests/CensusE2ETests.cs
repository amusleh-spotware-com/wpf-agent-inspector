using System.Text.Json;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class CensusE2ETests(AppsFixture apps)
{
    public static readonly HashSet<string> Exercised =
    [
        with(StringComparer.Ordinal),
        "list_apps", "attach", "launch", "detach", "app_info",
        "get_tree", "find_elements", "element_at", "get_focus",
        "get_properties", "get_property", "set_property", "binding_errors",
        "get_resources", "get_styles", "list_methods", "invoke_method",
        "trace_events", "trace_log", "screenshot", "highlight", "get_layout", "get_xaml",
        "interact", "send_input", "set_focus", "wait_for",
        "audit_ui", "get_datacontext", "set_resource",
        "dialogs", "assert", "snapshot", "force_state", "watch_property", "ui_health", "emulate", "record",
    ];

    private static readonly HashSet<string> Required =
    [
        with(StringComparer.Ordinal),
        "launch.path", "get_property.name", "set_property.name", "invoke_method.method",
        "highlight.element", "interact.element", "set_focus.element", "wait_for.element",
        "set_resource.key", "set_resource.value", "assert.element", "force_state.element",
    ];

    [Fact]
    public async Task EveryAdvertisedTool_HasAnE2ETest_AndNoExercisedToolIsGone()
    {
        var advertised = (await apps.Server.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Select(static tool => tool.Name).ToHashSet(StringComparer.Ordinal);

        Assert.Empty(advertised.Except(Exercised));
        Assert.Empty(Exercised.Except(advertised));
    }

    [Fact]
    public void EveryExercisedTool_IsActuallyCalledByAnE2ETest()
    {
        var sources = string.Join('\n', Directory.EnumerateFiles(Path.Combine(Repository.Root, "tests", "WpfAgentInspector.E2ETests"), "*.cs").Where(static file => !file.EndsWith("CensusE2ETests.cs", StringComparison.Ordinal)).Select(File.ReadAllText));
        var uncalled = Exercised.Where(tool => !sources.Contains("Async(\"" + tool + "\"", StringComparison.Ordinal) && !sources.Contains("\"call\", \"" + tool + "\"", StringComparison.Ordinal)).ToList();

        Assert.True(uncalled.Count is 0, "tools no E2E test calls: " + string.Join(", ", uncalled));
    }

    [Fact]
    public async Task EveryAdvertisedTool_IsTaughtByTheSkillAndBothReadmes()
    {
        var documents = await Task.WhenAll(
            File.ReadAllTextAsync(Path.Combine(Repository.Root, "README.md"), TestContext.Current.CancellationToken),
            File.ReadAllTextAsync(Path.Combine(Repository.Root, "NUGET_README.md"), TestContext.Current.CancellationToken),
            File.ReadAllTextAsync(Path.Combine(Repository.Root, "src", "WpfAgentInspector.Server", "Assets", "SKILL.md"), TestContext.Current.CancellationToken));
        var tools = await apps.Server.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        foreach (var tool in tools)
            Assert.All(documents, document => Assert.Contains("`" + tool.Name, document, StringComparison.Ordinal));
    }

    [Fact]
    public async Task EveryAdvertisedSchema_RequiresOnlyTheParametersThatMustBeGiven()
    {
        var tools = await apps.Server.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);
        var required = tools.SelectMany(static tool => Names(tool.JsonSchema).Select(name => tool.Name + "." + name)).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(Required.Order(StringComparer.Ordinal), required.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task EveryAdvertisedTool_HasADescriptionAndEveryElementToolTakesApp()
    {
        var tools = await apps.Server.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.All(tools, static tool => Assert.True(tool.Description?.Length > 60, tool.Name));
        Assert.All(tools.Where(static tool => tool.Name is not ("list_apps" or "launch")), static tool => Assert.True(tool.JsonSchema.GetProperty("properties").TryGetProperty("app", out _), tool.Name));
    }

    [Fact]
    public async Task EveryElementTool_AnswersAnUnknownSelectorWithARemedy()
    {
        var tools = await apps.Server.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);
        var elementTools = tools.Where(static tool => tool.JsonSchema.GetProperty("properties").TryGetProperty("element", out _) && !ElementOptional.ContainsKey(tool.Name)).Select(static tool => tool.Name).ToList();

        Assert.All(ElementOptional.Keys, name => Assert.Contains(tools, tool => tool.Name == name));

        Assert.True(elementTools.Count >= 15);

        foreach (var tool in elementTools)
        {
            var answer = await apps.Net11Async(tool, Args.Of(("element", "#NoSuchElementAnywhere"), ("name", "Text"), ("method", "Reset"), ("x", 1), ("y", 1), ("key", "AccentBrush"), ("value", "#FF0078D4")));

            Assert.True(answer.StartsWith("ERROR ", StringComparison.Ordinal) && answer.Contains("remedy:", StringComparison.Ordinal), tool + ": " + answer);
        }
    }

    private static readonly Dictionary<string, string> ElementOptional = new(StringComparer.Ordinal)
    {
        ["trace_events"] = "element= only scopes action=start; the default action=read never resolves it",
    };

    private static IEnumerable<string> Names(JsonElement schema) =>
        schema.TryGetProperty("required", out var required) ? required.EnumerateArray().Select(static name => name.GetString()!) : [];
}
