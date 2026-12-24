extern alias agent;

using agent::WpfAgentInspector.Agent.Diagnostics;
using agent::WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.UnitTests;

public sealed class TraceFoldTests
{
    private const string PathError = "System.Windows.Data Error: 40 : BindingExpression path error: 'Nme' property not found on 'object' ''Row' (HashCode=7)'. BindingExpression:Path=Nme; DataItem='Row' (HashCode=7); target element is 'TextBlock' (Name='A'); target property is 'Text' (type 'String')";

    [Fact]
    public void Fold_LinesThatDifferInNamesAndNumbers_KeepsTheNewestAndSumsTheCounts()
    {
        var folded = TraceFold.Fold([new TracedLine("row 'a' (HashCode=1)", 1, 1), new TracedLine("other", 2, 2), new TracedLine("row 'b' (HashCode=22)", 4, 3)]);

        Assert.Equal(["trace: row 'b' (HashCode=22)  x5", "trace: other  x2"], folded.Select(static line => line.Render()));
    }

    [Fact]
    public void Shape_KeepsTheUnquotedPath_SoTwoPathsStayTwoLines()
    {
        Assert.Equal(TraceFold.Shape(PathError), TraceFold.Shape(PathError.Replace("HashCode=7", "HashCode=8123", StringComparison.Ordinal)));
        Assert.NotEqual(TraceFold.Shape(PathError), TraceFold.Shape(PathError.Replace("Nme", "Titel", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("Nme", "TextBlock", "Text", true)]
    [InlineData("Name", "TextBlock", "Text", false)]
    [InlineData("Nme", "TextBox", "Text", false)]
    [InlineData("Nme", "TextBlock", "ToolTip", false)]
    public void Repeats_NeedsTheSamePathElementTypeAndProperty(string path, string element, string property, bool repeats) =>
        Assert.Equal(repeats, new BindingTarget(path, element, property).Repeats(PathError));
}
