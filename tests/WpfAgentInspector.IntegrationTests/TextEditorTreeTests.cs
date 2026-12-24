using System.Windows.Controls;
using System.Windows.Documents;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class TextEditorTreeTests(WpfHost host)
{
    [Fact]
    public async Task GetTree_HidesTheInternalsOfATextBoxUnlessPartsIsTrue()
    {
        var plain = await host.TextAsync("get_tree", ("element", "#NameBox"));
        var parts = await host.TextAsync("get_tree", ("element", "#NameBox"), ("parts", "true"));

        Assert.Matches(@"^1 nodes\ne\d+ TextBox #NameBox [^\n]*$", plain);
        Assert.Contains(" TextBoxView ", parts, StringComparison.Ordinal);
        Assert.Contains(" AdornerLayer ", parts, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetTree_HidesTheInternalsOfAPasswordBoxUnlessPartsIsTrue()
    {
        await using var window = await TemporaryWindow.ShowAsync(host, "SecretWindow", static () => new PasswordBox { Name = "Secret", Password = "hush" });

        var plain = await host.TextAsync("get_tree", ("element", "#Secret"));
        var parts = await host.TextAsync("get_tree", ("element", "#Secret"), ("parts", "true"));

        Assert.Matches(@"^1 nodes\ne\d+ PasswordBox #Secret [^\n]*$", plain);
        Assert.Contains(" TextBoxView ", parts, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetTree_KeepsTheControlsEmbeddedInARichTextBox()
    {
        await using var window = await TemporaryWindow.ShowAsync(host, "RichWindow", static () => new RichTextBox(new FlowDocument(new BlockUIContainer(new Button { Name = "Embedded", Content = "Go" }))) { Name = "Rich" });

        var plain = await host.TextAsync("get_tree", ("element", "#Rich"), ("depth", "40"));
        var parts = await host.TextAsync("get_tree", ("element", "#Rich"), ("depth", "40"), ("parts", "true"));

        Assert.Matches(@"^2 nodes\ne\d+ RichTextBox #Rich [^\n]*\n  e\d+ Button #Embedded ""Go""[^\n]*$", plain);
        Assert.Contains(" FlowDocumentView ", parts, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_SetValueWithDiff_ShowsTheNewTextAndNoEditorInternals()
    {
        await using var window = await TemporaryWindow.ShowAsync(host, "TypingWindow", static () => new TextBox { Name = "Typing", Text = "old" });

        var answer = await host.TextAsync("interact", ("element", "#Typing"), ("action", "set-value"), ("value", "new"), ("diff", "true"));

        Assert.Matches(@"\n\+ e\d+ TextBox #Typing ""new""", answer);
        Assert.DoesNotContain("TextBoxLineDrawingVisual", answer, StringComparison.Ordinal);
    }
}
