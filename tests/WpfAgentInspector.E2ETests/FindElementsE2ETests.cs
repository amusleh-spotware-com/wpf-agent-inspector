namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class FindElementsE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task FindElements_AnAutomationIdAsQuery_AnswersTheNameBoxInBothRuntimes()
    {
        var modern = await apps.Net11Async("find_elements", Args.Of(("query", "@NameInput")));
        var framework = await apps.CallAsync("find_elements", Args.Of(("app", apps.Net48.ToString(CultureInfo.InvariantCulture)), ("query", "@NameInput")));

        Assert.Matches(@"^1 elements\ne\d+ TextBox #NameBox @NameInput", modern);
        Assert.Matches(@"^1 elements\ne\d+ TextBox #NameBox @NameInput", framework);
    }

    [Fact]
    public async Task FindElements_AMisspeltName_ListsTheSaveButtonAsClosest()
    {
        var answer = await apps.Net11Async("find_elements", Args.Of(("name", "SaveButon")));

        Assert.Matches(@"^0 elements\nsearched \d+ windows?( and \d+ popups?)?, \d+ elements\nclosest:\n(e\d+ [^\n]*\n)*e\d+ Button #SaveButton", answer);
    }

    [Fact]
    public async Task FindElements_ThreeButtonsOfOneRow_NameTheirParentOnceInBothRuntimes()
    {
        const string Rows = @"^3 elements\ne\d+ Button #SaveButton [^\n<]*  < (e\d+) StackPanel #ButtonRow\n" +
            @"e\d+ Button #OpenSecondButton [^\n<]*  < \1\ne\d+ Button #DisabledButton [^\n<]*  < \1$";
        var modern = await apps.Net11Async("find_elements", Args.Of(("type", "ButtonBase"), ("root", "#ButtonRow")));
        var framework = await apps.CallAsync("find_elements", Args.Of(("app", apps.Net48.ToString(CultureInfo.InvariantCulture)), ("type", "ButtonBase"), ("root", "#ButtonRow")));

        Assert.Matches(Rows, modern);
        Assert.Matches(Rows, framework);
    }

    [Fact]
    public async Task GetTree_OfTheNameRow_HidesTheTextBoxInternalsUnlessPartsIsTrue()
    {
        var plain = await apps.Net11Async("get_tree", Args.Of(("element", "#NameRow")));
        var parts = await apps.Net11Async("get_tree", Args.Of(("element", "#NameRow"), ("parts", true)));

        Assert.StartsWith("5 nodes\n", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("TextBoxView", plain, StringComparison.Ordinal);
        Assert.Contains(" TextBoxView ", parts, StringComparison.Ordinal);
    }
}
