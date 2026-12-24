using System.Windows;
using System.Windows.Controls;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class FindElementsCommandTests(WpfHost host)
{
    [Theory]
    [InlineData("@NameInput", "TextBox #NameBox")]
    [InlineData("@Name*", "TextBox #NameBox")]
    [InlineData("#NameBox", "TextBox #NameBox")]
    [InlineData("#*Slider", "Slider #VolumeSlider")]
    [InlineData("TextBox#NameBox", "TextBox #NameBox")]
    [InlineData("Slider[0]", "Slider #VolumeSlider")]
    [InlineData("\"Save\"", "Button #SaveButton")]
    public async Task AQueryWrittenAsASelector_FindsWhatTheSelectorNames(string query, string expected)
    {
        var found = await host.TextAsync("find_elements", ("query", query), ("root", "#HostWindow"));

        Assert.Matches(@"^1 elements\ne\d+ " + expected + @"\b[^\n]*$", found);
    }

    [Fact]
    public async Task AQueryThatLooksLikeASelectorButIsText_StillFindsTheText()
    {
        await using var window = await TemporaryWindow.ShowAsync(host, "OrderWindow", static () => new TextBlock { Name = "OrderLabel", Text = "Order #42" });

        var found = await host.TextAsync("find_elements", ("query", "#42"), ("root", "#OrderWindow"));

        Assert.Matches(@"^1 elements\ne\d+ TextBlock #OrderLabel ""Order #42""", found);
    }

    [Fact]
    public async Task SeveralWords_ThatMatchOnlyOneByOne_SayWhichWordsWereMatched()
    {
        var words = await host.TextAsync("find_elements", ("query", "save zebra"), ("root", "#ButtonRow"));
        var phrase = await host.TextAsync("find_elements", ("query", "i agree"), ("root", "#Panel"));

        Assert.Matches(@"^\d+ elements \(matched any of: save, zebra\)\ne\d+ Button #SaveButton", words);
        Assert.Matches(@"^\d+ elements\ne\d+ CheckBox #AgreeBox", phrase);
    }

    [Theory]
    [InlineData("query")]
    [InlineData("name")]
    [InlineData("automationId")]
    [InlineData("text")]
    public async Task NoMatch_SaysWhatWasSearchedAndListsTheClosestElements(string argument)
    {
        var answer = await host.TextAsync("find_elements", (argument, "SaveButon"));

        Assert.Matches(@"^0 elements\nsearched \d+ windows?( and \d+ popups?)?, \d+ elements\nclosest:\n(e\d+ [^\n]*\n)*e\d+ Button #SaveButton", answer);
        Assert.InRange(answer.Split('\n').Length, 4, 8);
    }

    [Fact]
    public async Task NoMatchForAType_ListsTheClosestTypes()
    {
        var answer = await host.TextAsync("find_elements", ("type", "VolumeSlider"));

        Assert.Matches(@"\nclosest:\n(e\d+ [^\n]*\n)*e\d+ Slider #VolumeSlider", answer);
    }

    [Fact]
    public async Task NoMatchUnderARoot_NamesThatRoot_AndAddsNoClosestLineWhenNothingScores()
    {
        var answer = await host.TextAsync("find_elements", ("name", "Zzyqx"), ("root", "#ButtonRow"));

        Assert.Matches(@"^0 elements\nsearched under e\d+ StackPanel #ButtonRow, [1-9]\d* elements$", answer);
    }

    [Fact]
    public async Task NoVisibleMatch_CountsTheMatchesThatAreNotVisible()
    {
        await using var window = await TemporaryWindow.ShowAsync(host, "GhostWindow", static () => new StackPanel { Children = { Ghost(), Ghost() } });

        var answer = await host.TextAsync("find_elements", ("text", "ghost label"), ("visibleOnly", "true"), ("root", "#GhostWindow"));

        Assert.Matches(@"^0 elements\nsearched under e\d+ Window #GhostWindow, \d+ elements; 2 more match but are not visible$", answer);
    }

    [Fact]
    public async Task APropertyPathNoElementHas_IsNamed()
    {
        var every = await host.TextAsync("find_elements", ("property", "DataContext.Nope"), ("root", "#ButtonRow"));
        var button = await host.TextAsync("find_elements", ("property", "DataContext.Nope"), ("name", "SaveButton"), ("root", "#ButtonRow"));

        Assert.Matches(@"^0 elements\nsearched under [^\n]*\nno element has a property path 'DataContext\.Nope'$", every);
        Assert.EndsWith("\nthe other conditions match 1 element; none has a property path 'DataContext.Nope'", button, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APropertyThatExistsWithAnotherValue_IsNotReportedAsMissing()
    {
        var answer = await host.TextAsync("find_elements", ("property", "IsEnabled"), ("value", "False"), ("name", "SaveButton"), ("root", "#ButtonRow"));

        Assert.Matches(@"^0 elements\nsearched under e\d+ StackPanel #ButtonRow, \d+ elements$", answer);
    }

    private static TextBlock Ghost() => new() { Text = "ghost label", Visibility = Visibility.Collapsed };
}
