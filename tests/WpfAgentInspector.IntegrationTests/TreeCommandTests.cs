using System.Globalization;
using System.Windows;
using System.Windows.Input;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class TreeCommandTests(WpfHost host)
{
    [Fact]
    public async Task GetTree_ListsNamedElementsWithIdsTextAndSize()
    {
        var tree = await host.TextAsync("get_tree", ("element", "#HostWindow"));

        Assert.Matches(@"e\d+ TextBox #NameBox @NameInput ""[^""]*"" 200x\d+", tree);
        Assert.Matches(@"e\d+ Button #SaveButton ""Save""", tree);
        Assert.Matches(@"^\d+ nodes\n", tree);
    }

    [Fact]
    public async Task GetTree_HidesTemplatePartsUnlessPartsIsTrue()
    {
        var plain = await host.TextAsync("get_tree", ("element", "#SaveButton"));
        var parts = await host.TextAsync("get_tree", ("element", "#SaveButton"), ("parts", "true"));

        Assert.DoesNotContain("ContentPresenter", plain, StringComparison.Ordinal);
        Assert.Contains("ContentPresenter", parts, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetTree_DepthCut_CountsTheHiddenChildren()
    {
        var tree = await host.TextAsync("get_tree", ("element", "#Panel"), ("depth", "0"));

        Assert.Matches(@"StackPanel #Panel .* \+\d+", tree);
        Assert.StartsWith("1 nodes", tree, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetTree_LogicalTree_FollowsLogicalChildren()
    {
        var tree = await host.TextAsync("get_tree", ("element", "#Panel"), ("tree", "logical"));

        Assert.Contains("ListBox #ItemsList", tree, StringComparison.Ordinal);
        Assert.DoesNotContain("ContentPresenter", tree, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetTree_AutomationTree_NamesControlTypesAndPatterns()
    {
        var tree = await host.TextAsync("get_tree", ("element", "#Panel"), ("tree", "automation"));

        Assert.Matches(@"Button #SaveButton Button ""Save"".*\[Invoke\]", tree);
        Assert.Matches(@"CheckBox #AgreeBox CheckBox ""I agree"".*Toggle", tree);
    }

    [Fact]
    public async Task GetTree_RejectsAnUnknownTreeKind()
    {
        var reply = await host.SendAsync("get_tree", ("tree", "sideways"));

        Assert.False(reply.Succeeded);
        Assert.StartsWith("ERROR InvalidArgument", reply.Text, StringComparison.Ordinal);
        Assert.Contains("remedy:", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FindElements_ByBaseType_IncludesDerivedTypes()
    {
        var found = await host.TextAsync("find_elements", ("type", "ButtonBase"), ("root", "#Panel"));

        Assert.Contains("#SaveButton", found, StringComparison.Ordinal);
        Assert.Contains("#AgreeBox", found, StringComparison.Ordinal);
        Assert.Contains("< ", found, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FindElements_ExactType_ExcludesDerivedTypes()
    {
        var found = await host.TextAsync("find_elements", ("type", "ButtonBase"), ("exact", "true"), ("root", "#Panel"));

        Assert.StartsWith("0 elements", found, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FindElements_ByPropertyPredicateAndWildcardName()
    {
        var byProperty = await host.TextAsync("find_elements", ("property", "IsEnabled"), ("value", "True"), ("name", "Agree*"));
        var byText = await host.TextAsync("find_elements", ("text", "hidden det"), ("root", "#Panel"), ("tree", "logical"));

        Assert.StartsWith("1 elements", byProperty, StringComparison.Ordinal);
        Assert.Contains("#AgreeBox", byProperty, StringComparison.Ordinal);
        Assert.Contains("Hidden details", byText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FindElements_WithoutAFilter_IsRefused()
    {
        var reply = await host.SendAsync("find_elements");

        Assert.False(reply.Succeeded);
        Assert.Contains("needs at least one of", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ElementAt_TheCenterOfTheSaveButton_AnswersTheButtonAndItsAncestors()
    {
        var center = await host.RunAsync(() => Center(host.Window, "SaveButton"));
        var hit = await host.TextAsync("element_at", ("x", center.X.ToString("R", CultureInfo.InvariantCulture)), ("y", center.Y.ToString("R", CultureInfo.InvariantCulture)));

        Assert.StartsWith("e", hit, StringComparison.Ordinal);
        Assert.Contains("Button #SaveButton", hit.Split('\n')[0], StringComparison.Ordinal);
        Assert.Contains("in: ", hit, StringComparison.Ordinal);
        Assert.Contains("#ButtonRow", hit, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ElementAt_UnderAHighlight_AnswersTheElementNotTheAdorner()
    {
        await host.TextAsync("highlight", ("element", "#SaveButton"), ("seconds", "5"));

        var hit = await host.TextAsync("element_at", ("element", "#SaveButton"), ("x", "5"), ("y", "5"));

        Assert.Contains("Button #SaveButton", hit.Split('\n')[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Adorner", hit, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ElementAt_OverAHitTestableAdorner_AnswersTheAdornerLikeARealClick()
    {
        var adorner = await host.RunAsync(() => ClickableAdorner.Attach((UIElement)Find(host.Window, "AgreeBox")));

        try
        {
            var hit = await host.TextAsync("element_at", ("element", "#AgreeBox"), ("x", "3"), ("y", "3"));

            Assert.Contains("ClickableAdorner", hit.Split('\n')[0], StringComparison.Ordinal);
        }
        finally
        {
            await host.RunAsync(adorner.Detach);
        }
    }

    [Fact]
    public async Task ElementAt_RelativeToAnElement_ResolvesItsCoordinates()
    {
        var hit = await host.TextAsync("element_at", ("element", "#SaveButton"), ("x", "5"), ("y", "5"));

        Assert.Contains("#SaveButton", hit, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppInfo_NamesTheRuntimeAndEveryRoot()
    {
        var info = await host.TextAsync("app_info");

        Assert.Contains("runtime=.NET", info, StringComparison.Ordinal);
        Assert.Contains("Window #HostWindow", info, StringComparison.Ordinal);
        Assert.Matches(@"\d+ roots on \d+ UI threads", info);
    }

    [Fact]
    public async Task GetFocus_ReportsLogicalFocusInTheWindow()
    {
        await host.RunAsync(() => SetFocus(host.Window, Find(host.Window, "NameBox")));

        var focus = await host.TextAsync("get_focus");

        Assert.Contains("logical focus in ", focus, StringComparison.Ordinal);
        Assert.Contains("#NameBox", focus, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("#SaveButton", "Button #SaveButton")]
    [InlineData("@NameInput", "TextBox #NameBox")]
    [InlineData("\"Save\"", "Button #SaveButton")]
    [InlineData("Slider[0]", "Slider #VolumeSlider")]
    [InlineData("CheckBox#AgreeBox", "CheckBox #AgreeBox")]
    public async Task Selectors_ResolveTheIntendedElement(string selector, string expected)
    {
        var tree = await host.TextAsync("get_tree", ("element", selector), ("depth", "0"));

        Assert.Contains(expected, tree, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("TextBlock", "ERROR AmbiguousElement")]
    [InlineData("#NoSuchElement", "ERROR ElementNotFound")]
    [InlineData("e99999999", "ERROR ElementGone")]
    public async Task Selectors_RefuseWhatTheyCannotResolveUniquely(string selector, string expected)
    {
        var reply = await host.SendAsync("get_tree", ("element", selector));

        Assert.False(reply.Succeeded);
        Assert.StartsWith(expected, reply.Text, StringComparison.Ordinal);
        Assert.Contains("remedy:", reply.Text, StringComparison.Ordinal);
    }

    private static DependencyObject Find(Window window, string name) => LogicalTreeHelper.FindLogicalNode(window, name);

    private static bool SetFocus(DependencyObject scope, object element)
    {
        FocusManager.SetFocusedElement(scope, (IInputElement)element);

        return true;
    }

    private static Point Center(Window window, string name)
    {
        var element = (FrameworkElement)Find(window, name);

        return element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
    }
}
