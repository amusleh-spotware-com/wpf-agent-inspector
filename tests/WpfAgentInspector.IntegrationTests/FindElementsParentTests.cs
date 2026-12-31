using System.Windows.Controls;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class FindElementsParentTests(WpfHost host)
{
    [Fact]
    public async Task TwoParentsThatLookAlike_AreEachNamedOnce_ThenOnlyByTheirOwnId()
    {
        await using var window = await TemporaryWindow.ShowAsync(host, "TwinWindow", static () => new StackPanel { Children = { Pair("LeftFirst", "LeftLast"), Pair("RightFirst", "RightLast") } });

        var found = await host.TextAsync("find_elements", ("type", "Button"), ("root", "#TwinWindow"));

        Assert.Matches(
            @"^4 elements\ne\d+ Button #LeftFirst [^\n<]*  < (e\d+) StackPanel\ne\d+ Button #LeftLast [^\n<]*  < \1\n" +
            @"e\d+ Button #RightFirst [^\n<]*  < (?!\1 )(e\d+) StackPanel\ne\d+ Button #RightLast [^\n<]*  < \2$",
            found);
    }

    [Fact]
    public async Task AParentThatIsAnEarlierRow_IsOnlyItsId_AndTheNextAnswerNamesParentsAgain()
    {
        await using var window = await TemporaryWindow.ShowAsync(host, "RowWindow", static () => Pair("NestFirst", "NestLast", "NestPanel"));

        var first = await host.TextAsync("find_elements", ("name", "Nest*"), ("root", "#RowWindow"));
        var second = await host.TextAsync("find_elements", ("name", "Nest*"), ("root", "#RowWindow"));

        Assert.Matches(
            @"^3 elements\n(e\d+) StackPanel #NestPanel [^\n<]*  < e\d+ Window #RowWindow\n" +
            @"e\d+ Button #NestFirst [^\n<]*  < \1\ne\d+ Button #NestLast [^\n<]*  < \1$",
            first);
        Assert.Equal(first, second);
    }

    private static StackPanel Pair(string first, string last, string name = "") =>
        new() { Name = name, Children = { new Button { Name = first, Content = first }, new Button { Name = last, Content = last } } };
}
