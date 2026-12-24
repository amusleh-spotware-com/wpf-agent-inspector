extern alias agent;

using agent::WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.UnitTests;

public sealed class CallArgumentsTests
{
    [Theory]
    [InlineData("text")]
    [InlineData("value")]
    [InlineData("args")]
    [InlineData("userPassword")]
    [InlineData("TokenFile")]
    public void Render_APrivateArgument_ShowsOnlyItsLength(string name) =>
        Assert.Equal(" (element=e12, " + name + "=(12 chars))", Render(("element", "e12"), (name, "hunter2hunte")));

    [Fact]
    public void Render_ALongValue_IsCutToSixtyCharacters()
    {
        Assert.Equal(" (name=" + new string('x', 60) + "…)", Render(("name", new string('x', 61))));
        Assert.Equal(" (name=" + new string('x', 60) + ")", Render(("name", new string('x', 60))));
    }

    [Fact]
    public void Render_MoreThanFiveArguments_SaysHowManyAreNotShown() =>
        Assert.Equal(" (a=1, b=2, c=3, d=4, e=5, +2 more)", Render(("a", "1"), ("b", "2"), ("c", "3"), ("d", "4"), ("e", "5"), ("f", "6"), ("g", "7")));

    [Fact]
    public void Render_KeepsTheErrorOnOneLine_AndSkipsEmptyArguments()
    {
        Assert.Equal(" (names=Width,Height, query=a  b)", Render(("names", "Width\u001FHeight"), ("filter", string.Empty), ("query", "a\r\nb")));
        Assert.Equal(string.Empty, Render(("filter", string.Empty)));
    }

    private static string Render(params (string Name, string Value)[] arguments) =>
        CallArguments.Render([.. arguments.Select(static argument => KeyValuePair.Create(argument.Name, argument.Value))]);
}
