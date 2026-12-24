extern alias agent;

using agent::WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.UnitTests;

public sealed class FindQueryTests
{
    [Theory]
    [InlineData("@NameInput", null, null, "NameInput", null, null)]
    [InlineData("#Save*", null, "Save*", null, null, null)]
    [InlineData("TextBox#NameBox", "TextBox", "NameBox", null, null, null)]
    [InlineData("Slider[1]", "Slider", null, null, null, 1)]
    [InlineData("\"Save it\"", null, null, null, "Save it", null)]
    public void ASelectorQuery_IsReadAsThatSelectorBeforeItIsReadAsText(string query, string? type, string? name, string? automationId, string? text, int? index)
    {
        var readings = FindQuery.Readings(query);

        Assert.Equal(2, readings.Count);
        Assert.Equal(new ElementQuery(type, name, automationId, text, index), readings[0].Selector);
        Assert.Null(readings[1].Selector);
        Assert.Equal([query], readings[1].Fragments);
    }

    [Theory]
    [InlineData("save")]
    [InlineData("#")]
    [InlineData("[3]")]
    public void AQueryThatNamesNoSelector_HasOneReading(string query)
    {
        var reading = Assert.Single(FindQuery.Readings(query));

        Assert.Null(reading.Selector);
        Assert.Equal([query], reading.Fragments);
        Assert.Empty(reading.Note);
    }

    [Fact]
    public void SeveralWords_AreReadAsAWholeFirstAndThenWordByWord()
    {
        var readings = FindQuery.Readings("save my order Save");

        Assert.Equal(2, readings.Count);
        Assert.Equal(["save my order Save"], readings[0].Fragments);
        Assert.Equal(["save", "order"], readings[1].Fragments);
        Assert.Equal(" (matched any of: save, order)", readings[1].Note);
    }
}
