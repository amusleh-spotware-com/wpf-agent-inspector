using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class BindingExplainTests(WpfHost host)
{
    [Fact]
    public async Task Explain_ANullInTheMiddle_StopsThereAndNamesTheFallback()
    {
        var text = await ExplainAsync(static () => new Binding("Nobody.Name") { FallbackValue = "n/a" });

        Assert.Matches(@"explain:\n  source: ExplainModel \(DataContext of e\d+ TextBlock #Explained\)\n  \.Nobody = null  <- stops here\n  FallbackValue used: ""n/a""\n  target: \.Text = ""n/a""$", text);
    }

    [Fact]
    public async Task Explain_AMissingMember_NamesTheTypeAndTheClosestProperty()
    {
        var text = await ExplainAsync(static () => new Binding("Customer.Nmae"));

        Assert.Contains("  .Customer : ExplainCustomer\n  .Nmae - ExplainCustomer has no property 'Nmae', closest: Name  <- stops here\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Explain_AnIndexer_ShowsTheItemAndAnIndexPastTheEnd()
    {
        var item = await ExplainAsync(static () => new Binding("Items[1]"));
        var past = await ExplainAsync(static () => new Binding("Items[7]"));

        Assert.Contains("  .Items : List<String>\n  [1] = \"Beta\" : String\n", item, StringComparison.Ordinal);
        Assert.Contains("  [7] - '7' is not an index below 2 for path  <- stops here", past, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Explain_AnAttachedProperty_IsReadByItsOwner()
    {
        var text = await ExplainAsync(static () => new Binding { Path = new PropertyPath(Grid.RowProperty), RelativeSource = RelativeSource.Self });

        Assert.Contains("(RelativeSource=Self)\n  .(Grid.Row) = 0 : Int32\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Explain_AConverterAndAFormat_AreNamedBeforeTheTargetValue()
    {
        var shown = await ExplainAsync(static () => new Binding("IsShown") { Converter = new BooleanToVisibilityConverter() }, UIElement.VisibilityProperty);
        var formatted = await ExplainAsync(static () => new Binding("Customer.Name") { StringFormat = "Dear {0}" });

        Assert.EndsWith("  .IsShown = True : Boolean\n  converter: BooleanToVisibilityConverter\n  target: .Visibility = Visible", shown, StringComparison.Ordinal);
        Assert.EndsWith("  .Name = \"Alice\" : String\n  StringFormat: Dear {0}\n  target: .Text = \"Dear Alice\"", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Explain_AMultiBinding_WalksEveryChild()
    {
        var text = await ExplainAsync(static () => new MultiBinding { StringFormat = "{0}-{1}", Bindings = { new Binding("Customer.Name"), new Binding("Nobody.Name") } });

        Assert.Contains("  MultiBinding: 2 bindings\n  1: Path=Customer.Name status=", text, StringComparison.Ordinal);
        Assert.Contains("    .Name = \"Alice\" : String\n  2: Path=Nobody.Name status=", text, StringComparison.Ordinal);
        Assert.Contains("    .Nobody = null  <- stops here\n  StringFormat: {0}-{1}\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Explain_APriorityBinding_MarksTheActiveChild()
    {
        var text = await ExplainAsync(static () => new PriorityBinding { Bindings = { new Binding("Nmae"), new Binding("Customer.Name") } });

        Assert.Matches(@"  1: Path=Nmae status=\w+\n", text);
        Assert.Matches(@"  2: Path=Customer\.Name status=Active  <- active\n", text);
    }

    [Fact]
    public async Task Explain_AThrowingGetter_ShowsTheExceptionAndStops()
    {
        var text = await ExplainAsync(static () => new Binding("Throws.Length"));

        Assert.Contains("  .Throws threw InvalidOperationException: getter failed  <- stops here\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("  .Length", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Explain_NoSource_SaysWhy()
    {
        var context = await ExplainAsync(static () => new Binding("Customer"), withContext: false);
        var element = await ExplainAsync(static () => new Binding("Text") { ElementName = "Nowhere" });
        var ancestor = await ExplainAsync(static () => new Binding("Tag") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(ListBox), 1) });

        Assert.Matches(@"  source: none - DataContext is null: no ancestor up to e\d+ Window #ExplainWindow sets it\n", context);
        Assert.Matches(@"  source: none - no element named 'Nowhere' in the name scope of e\d+ TextBlock #Explained\n", element);
        Assert.Matches(@"  source: none - no ListBox at level 1 above e\d+ TextBlock #Explained\n", ancestor);
    }

    [Fact]
    public async Task Explain_AnUnboundProperty_AnswersWhereItsValueComesFrom()
    {
        var text = await ExplainAsync(static () => null);
        var plain = await host.TextAsync("get_property", ("element", "#NameBox"), ("name", "Text"));

        Assert.Contains("value: \"plain\"\n", text, StringComparison.Ordinal);
        Assert.EndsWith("\nnot bound - its value comes from Local", text, StringComparison.Ordinal);
        Assert.DoesNotContain("explain:", plain, StringComparison.Ordinal);
    }

    private async Task<string> ExplainAsync(Func<BindingBase?> binding, DependencyProperty? property = null, bool withContext = true)
    {
        var bound = property ?? TextBlock.TextProperty;
        var window = await host.RunAsync(() => Shown(binding(), bound, withContext));

        try
        {
            await host.RunAsync(static () => true, DispatcherPriority.ContextIdle);

            return await host.TextAsync("get_property", ("element", "#Explained"), ("name", bound.Name), ("explain", "true"));
        }
        finally
        {
            await host.RunAsync(() => { window.Close(); return true; });
        }
    }

    private static Window Shown(BindingBase? binding, DependencyProperty property, bool withContext)
    {
        var text = new TextBlock { Name = "Explained", Text = "plain" };
        var window = new Window { Name = "ExplainWindow", Width = 300, Height = 120, ShowActivated = false, Content = text };

        if (withContext)
            window.DataContext = new ExplainModel();

        if (binding is not null)
            text.SetBinding(property, binding);

        window.Show();
        window.UpdateLayout();

        return window;
    }
}

internal sealed record ExplainCustomer(string Name);

internal sealed class ExplainModel
{
    public ExplainCustomer Customer { get; } = new("Alice");

    public ExplainCustomer? Nobody { get; }

    public List<string> Items { get; } = ["Alpha", "Beta"];

    public bool IsShown { get; } = true;

    public string Throws => Items.Count > 0 ? throw new InvalidOperationException("getter failed") : string.Empty;
}
