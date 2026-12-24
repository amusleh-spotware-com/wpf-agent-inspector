using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Diagnostics;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class BindingErrorsFoldTests(WpfHost host)
{
    [Fact]
    public async Task BindingErrors_ThreeLinesOfOneShape_AreOneExampleWithACount()
    {
        AddAlike("fold probe");

        var folded = await host.TextAsync("binding_errors", ("max", "2000"));
        var verbose = await host.TextAsync("binding_errors", ("verbose", "true"));

        Assert.Contains("trace: System.Windows.Data Error: 17 : fold probe 'row3' (HashCode=300)  x3", folded, StringComparison.Ordinal);
        Assert.DoesNotContain("'row1'", folded, StringComparison.Ordinal);
        Assert.Matches(@"^[^\n]* - not listed: [^\n]*\d+ folded into a line of the same shape; verbose=true lists every line\n", folded);
        Assert.All(["fold probe 'row1' (HashCode=100)", "fold probe 'row2' (HashCode=200)", "fold probe 'row3' (HashCode=300)"], line => Assert.Contains(line, verbose, StringComparison.Ordinal));
        Assert.DoesNotContain("not listed", verbose, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BindingErrors_Max_ListsLiveBindingsFirstAndCountsTheRest()
    {
        AddAlike("max probe");

        var lines = (await host.TextAsync("binding_errors", ("max", "1"))).Split('\n');

        Assert.Equal(2, lines.Length);
        Assert.Matches(@"\d+ past max=1; verbose=true lists every line$", lines[0]);
        Assert.Matches(@"^e\d+ .*PathError\)", lines[1]);
    }

    [Fact]
    public async Task BindingErrors_TheTraceOfALiveBrokenBinding_IsCountedAndNotListedTwice()
    {
        var window = await host.RunAsync(Shown);

        try
        {
            await host.RunAsync(static () => true, DispatcherPriority.ContextIdle);

            var folded = await host.TextAsync("binding_errors", ("max", "2000"));
            var verbose = await host.TextAsync("binding_errors", ("verbose", "true"));

            Assert.Contains("TextBlock #Repeated .Text  +Binding(RepeatedMissing PathError)", folded, StringComparison.Ordinal);
            Assert.DoesNotContain("BindingExpression:Path=RepeatedMissing;", folded, StringComparison.Ordinal);
            Assert.Matches(@"^[^\n]* - not listed: [1-9]\d* traced for a live binding", folded);
            Assert.Contains("BindingExpression:Path=RepeatedMissing;", verbose, StringComparison.Ordinal);
        }
        finally
        {
            await host.RunAsync(() => { window.Close(); return true; });
        }
    }

    private static void AddAlike(string text)
    {
        foreach (var row in Enumerable.Range(1, 3))
            TraceLog.Add(FormattableString.Invariant($"System.Windows.Data Error: 17 : {text} 'row{row}' (HashCode={row}00)"));
    }

    private static Window Shown()
    {
        var text = new TextBlock { Name = "Repeated", DataContext = new SampleModel() };
        var window = new Window { Name = "RepeatedWindow", Width = 300, Height = 120, ShowActivated = false, Content = text };

        text.SetBinding(TextBlock.TextProperty, new Binding("RepeatedMissing"));
        window.Show();
        window.UpdateLayout();

        return window;
    }
}
