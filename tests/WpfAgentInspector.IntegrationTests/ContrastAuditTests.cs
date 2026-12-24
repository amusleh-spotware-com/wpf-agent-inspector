using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class ContrastAuditTests(WpfHost host)
{
    private static readonly Color Literal = Color.FromRgb(0x12, 0x34, 0x56);

    [Fact]
    public async Task AuditUi_FaintTextOnTheWindowsBackground_NamesBothColoursAndTheRatio()
    {
        var report = await AuditAsync("FaintWindow", static () => new StackPanel { Children = { Label("Faint", 0x99) } });

        Assert.Contains(" unnamed controls, 1 low contrast - ", report, StringComparison.Ordinal);
        Assert.Matches(@"\n  e\d+ TextBlock #Faint ""Faint"" 2\.8:1 needs 4\.5:1 \(#FF999999 on #FFFFFFFF\)$", report);
    }

    [Theory]
    [InlineData(0x76, 12.0, false, 0)]
    [InlineData(0x77, 12.0, false, 1)]
    [InlineData(0x77, 23.0, false, 1)]
    [InlineData(0x77, 24.0, false, 0)]
    [InlineData(0x77, 18.0, true, 1)]
    [InlineData(0x77, 19.0, true, 0)]
    public async Task AuditUi_TheThresholdFollowsTheTextSize(int grey, double size, bool bold, int failures)
    {
        var report = await AuditAsync("SizeWindow", () => Sized(Label("Sized", grey), size, bold));

        Assert.Contains($", {failures} low contrast - ", report, StringComparison.Ordinal);
        Assert.DoesNotContain("needs review", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuditUi_TextThatIsDisabledOrFullyTransparent_IsSkipped()
    {
        var report = await AuditAsync("SkippedWindow", static () => new StackPanel { Children = { new StackPanel { IsEnabled = false, Children = { Label("Off", 0x99) } }, new Border { Opacity = 0, Child = Label("Unseen", 0x99) } } });

        Assert.Contains(", 0 low contrast - ", report, StringComparison.Ordinal);
        Assert.DoesNotContain("needs review", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuditUi_ATranslucentLayerAndAnOpacity_AreCompositedBeforeTheRatio()
    {
        var report = await AuditAsync("LayerWindow", static () => new StackPanel { Children = { new Border { Background = Solid(Color.FromArgb(0x80, 0, 0, 0)), Child = Label("Layered", 0xFF) }, new Border { Opacity = 0.4, Child = Label("Faded", 0x00) } } });

        Assert.Contains("#Layered \"Layered\" 4:1 needs 4.5:1 (#FFFFFFFF on #FF7F7F7F)", report, StringComparison.Ordinal);
        Assert.Contains("#Faded \"Faded\" 2.8:1 needs 4.5:1 (#FF999999 on #FFFFFFFF)", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuditUi_ASolidPlateBehindTheText_IsItsBackground()
    {
        var report = await AuditAsync("PlateWindow", static () => new Grid { Children = { new Border { Background = Solid(Color.FromRgb(0x33, 0x33, 0x33)) }, Label("Plated", 0x00) } });

        Assert.Contains("#Plated \"Plated\" 1.6:1 needs 4.5:1 (#FF000000 on #FF333333)", report, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("gradient", "LinearGradientBrush behind it")]
    [InlineData("overlap", "another element between it and its background")]
    [InlineData("nested", "another element between it and its background")]
    [InlineData("drawn", "another element between it and its background")]
    [InlineData("effect", "effect")]
    [InlineData("runs", "runs with their own colours")]
    public async Task AuditUi_ABackgroundItCannotProve_NeedsReviewAndIsNotAFailure(string scene, string doubt)
    {
        var report = await AuditAsync("ReviewWindow", () => Unprovable(scene, Label("Doubtful", 0x99)));

        Assert.Contains(", 0 low contrast - ", report, StringComparison.Ordinal);
        Assert.Matches(@"\ncontrast needs review: 1 texts [^\n]*: e\d+ TextBlock #Doubtful ""[^""]*"" \(" + doubt + @"\)$", report);
    }

    [Fact]
    public async Task AuditUi_ANestedElementThatPaintsNothingOrPaintsElsewhere_LeavesTheRatioProven()
    {
        var report = await AuditAsync("ClearWindow", static () => new Grid { Children = { new Grid { Children = { new Border { Background = Brushes.Transparent }, new Rectangle { Fill = Brushes.Black, Width = 5, Height = 5, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom } } }, new TextBlock { Name = "Clear", Text = "Clear", Foreground = Solid(Color.FromRgb(0x99, 0x99, 0x99)), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top } } });

        Assert.Contains(", 1 low contrast - ", report, StringComparison.Ordinal);
        Assert.DoesNotContain("needs review", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuditUi_FiveEqualListRows_AreOneContrastLine()
    {
        var report = await AuditAsync("RowsWindow", static () => new ListBox { IsHitTestVisible = false, Background = Brushes.White, Foreground = Solid(Color.FromRgb(0x99, 0x99, 0x99)), ItemsSource = Enumerable.Range(1, 5).Select(static row => "row " + row).ToList() });

        Assert.Contains(", 5 low contrast - ", report, StringComparison.Ordinal);
        Assert.Matches(@"low contrast \([^\n]*\n  e\d+ TextBlock ""row 1"" 2\.8:1 needs 4\.5:1 \(#FF999999 on #FFFFFFFF\) x5$", report);
    }

    [Fact]
    public async Task AuditUi_FiveButtonsOfOneTemplate_FoldItsLiteralColourButCountEveryUse()
    {
        var report = await AuditAsync("FoldWindow", static () => Buttons(5));

        Assert.Contains(", 1 off-theme colours (5 uses), ", report, StringComparison.Ordinal);
        Assert.Matches(@"\n  #FF123456 x5: e\d+ Border\.Background ParentTemplate x5\n", report + "\n");
    }

    [Fact]
    public async Task AuditUi_AColourBoundLaterInTheTree_LegitimisesTheTemplateLiteral()
    {
        var report = await AuditAsync("BoundPaletteWindow", static () => new StackPanel { Children = { Buttons(2), BoundBadge() } });

        Assert.Contains(", 0 off-theme colours (0 uses), ", report, StringComparison.Ordinal);
        Assert.DoesNotContain("#FF123456", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuditUi_ABindingThatOnlyPassesOnAnotherElementsLiteral_DoesNotLegitimiseIt()
    {
        var report = await AuditAsync("PassedOnWindow", static () => PassedOn());

        Assert.Matches(@"\n  #FF123456 x1: e\d+ Button\.Background Local\n", report + "\n");
    }

    private async Task<string> AuditAsync(string name, Func<UIElement> content)
    {
        var window = await host.RunAsync(() => Shown(name, content()));

        try
        {
            return await host.TextAsync("audit_ui", ("element", "#" + name));
        }
        finally
        {
            await host.RunAsync(() =>
            {
                window.Close();

                return true;
            });
        }
    }

    private static Window Shown(string name, UIElement content)
    {
        var window = new Window { Name = name, Width = 420, Height = 320, ShowActivated = false, Background = Brushes.White, Content = content };

        window.Resources["Paper"] = Brushes.White;
        window.Show();
        window.UpdateLayout();

        return window;
    }

    private static SolidColorBrush Solid(Color color) => new(color);

    private static TextBlock Label(string name, int grey) =>
        new() { Name = name, Text = name, Foreground = Solid(Color.FromRgb((byte)grey, (byte)grey, (byte)grey)) };

    private static TextBlock Sized(TextBlock block, double size, bool bold)
    {
        block.FontSize = size;
        block.FontWeight = bold ? FontWeights.Bold : FontWeights.Normal;

        return block;
    }

    private static UIElement Unprovable(string scene, TextBlock block) => scene switch
    {
        "gradient" => new Border { Background = new LinearGradientBrush(Colors.White, Colors.Black, 0), Child = block },
        "overlap" => new Grid { Children = { new Ellipse { Fill = Brushes.Black }, block } },
        "nested" => new Grid { Children = { new Grid { Children = { new Rectangle { Fill = Brushes.Black } } }, block } },
        "drawn" => new Grid { Children = { new Viewbox { Stretch = Stretch.Fill, Child = new Canvas { Width = 10, Height = 10, Background = Brushes.Black } }, block } },
        "effect" => new Border { Effect = new System.Windows.Media.Effects.BlurEffect(), Child = block },
        _ => WithOwnRun(block),
    };

    private static TextBlock WithOwnRun(TextBlock block)
    {
        block.Inlines.Add(new Run(" red") { Foreground = Brushes.Red });

        return block;
    }

    private static Button Templated(ControlTemplate template) =>
        new() { Template = template, Width = 40, Height = 20, Content = "b" };

    private static StackPanel Buttons(int count)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        var panel = new StackPanel();

        border.SetValue(Border.BackgroundProperty, Solid(Literal));

        for (var index = 0; index < count; index++)
            panel.Children.Add(Templated(template));

        return panel;
    }

    private static Border BoundBadge()
    {
        var badge = new Border { Width = 10, Height = 10, DataContext = new { Accent = Solid(Literal) } };

        badge.SetBinding(Border.BackgroundProperty, new Binding("Accent"));

        return badge;
    }

    private static Button PassedOn()
    {
        var border = new FrameworkElementFactory(typeof(Border));

        border.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });

        var button = Templated(new ControlTemplate(typeof(Button)) { VisualTree = border });

        button.Background = Solid(Literal);

        return button;
    }
}
