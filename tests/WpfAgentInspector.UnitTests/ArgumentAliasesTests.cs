using System.Text.Json;
using ModelContextProtocol.Protocol;
using WpfAgentInspector.Server;

namespace WpfAgentInspector.UnitTests;

public sealed class ArgumentAliasesTests
{
    private const string Tree = "app element depth max";
    private const string Wait = "element app property equals gone timeoutMs";
    private const string Note = "read root= as element=";

    [Theory]
    [InlineData("get_tree", Tree, "root", "element")]
    [InlineData("get_tree", Tree, "selector", "element")]
    [InlineData("get_tree", Tree, "id", "element")]
    [InlineData("get_tree", Tree, "limit", "max")]
    [InlineData("get_tree", Tree, "count", "max")]
    [InlineData("get_tree", Tree, "process", "app")]
    [InlineData("get_tree", Tree, "pid", "app")]
    [InlineData("find_elements", "app query property root max", "element", "root")]
    [InlineData("get_property", "name app element", "property", "name")]
    [InlineData("get_properties", "app element filter all", "names", "filter")]
    [InlineData("wait_for", Wait, "timeout_ms", "timeoutMs")]
    [InlineData("wait_for", Wait, "TimeoutMs", "timeoutMs")]
    public void Bind_ANameOnlyOneArgumentCanMean_BindsItAndSaysSo(string tool, string declared, string given, string expected)
    {
        var binding = ArgumentAliases.Bind(tool, Schema(declared), Given((given, "\"x\"")));

        Assert.NotNull(binding);
        Assert.Equal([expected], binding.Arguments.Keys);
        Assert.Equal("x", binding.Arguments[expected].GetString());
        Assert.Equal("read " + given + "= as " + expected + "=", binding.Note);
    }

    [Theory]
    [InlineData("get_tree", Tree, "root", "element")]
    [InlineData("get_tree", Tree, "limit", "count")]
    [InlineData("get_tree", Tree, "root", "match")]
    [InlineData("wait_for", Wait, "element", "timeout")]
    [InlineData("snapshot", "app action name element", "action", "property")]
    [InlineData("trace_log", "app filter max", "app", "names")]
    public void Bind_ATakenSharedOrUnprovenTarget_IsNull(string tool, string declared, string first, string second) =>
        Assert.Null(ArgumentAliases.Bind(tool, Schema(declared), Given((first, "\"x\""), (second, "\"y\""))));

    [Fact]
    public void Bind_ANumericPidAndAListOfNames_BecomeTheTextTheToolTakes()
    {
        var binding = ArgumentAliases.Bind("get_properties", Schema("app element filter all"), Given(("pid", "1234"), ("names", "[\"Width\",\"Height\"]"), ("all", "true")));

        Assert.NotNull(binding);
        Assert.Equal("1234", binding.Arguments["app"].GetString());
        Assert.Equal("Width,Height", binding.Arguments["filter"].GetString());
        Assert.True(binding.Arguments["all"].GetBoolean());
        Assert.Equal("read pid= as app=, names= as filter=", binding.Note);
    }

    [Theory]
    [InlineData("get_tree", Tree, "mx", "rename the argument;")]
    [InlineData("get_tree", Tree, "dept", "did you mean depth=? - rename the argument;")]
    [InlineData("get_tree", Tree, "maxNodes", "did you mean max=? - rename the argument;")]
    [InlineData("wait_for", Wait, "timeout", "timeoutMs= is in milliseconds, e.g. timeoutMs=30000 - rename the argument;")]
    [InlineData("launch", "path args timeoutSeconds", "timeout", "did you mean timeoutSeconds=? - rename the argument;")]
    public void Remedy_NamesTheOneClosestArgument(string tool, string declared, string given, string expected) =>
        Assert.StartsWith(expected, ArgumentHints.Remedy(tool, declared.Split(' '), [given]), StringComparison.Ordinal);

    [Fact]
    public void Noted_ATextAndAnImage_AppendsToTheTextAndLeavesTheImage()
    {
        var image = ImageContentBlock.FromBytes(new byte[] { 1, 2, 3 }, "image/png");
        var noted = ArgumentCheck.Noted(new CallToolResult { Content = [new TextContentBlock { Text = "e1 Window" }, image] }, Note);

        Assert.Equal(2, noted.Content.Count);
        Assert.Equal("e1 Window\n" + Note, Assert.IsType<TextContentBlock>(noted.Content[0]).Text);
        Assert.Same(image, noted.Content[1]);
    }

    [Fact]
    public void Noted_OnlyAnImage_GetsTheNoteAsItsOwnText()
    {
        var noted = ArgumentCheck.Noted(new CallToolResult { Content = [ImageContentBlock.FromBytes(new byte[] { 1 }, "image/png")] }, Note);

        Assert.Equal(Note, Assert.IsType<TextContentBlock>(noted.Content[1]).Text);
    }

    private static JsonElement Schema(string declared) =>
        JsonSerializer.SerializeToElement(new { properties = declared.Split(' ').ToDictionary(static name => name, static _ => new { }) });

    private static Dictionary<string, JsonElement> Given(params (string Name, string Json)[] arguments) =>
        arguments.ToDictionary(static argument => argument.Name, static argument => JsonElement.Parse(argument.Json), StringComparer.Ordinal);
}
