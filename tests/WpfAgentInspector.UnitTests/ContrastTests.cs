extern alias agent;

using System.Windows.Media;
using agent::WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.UnitTests;

public sealed class ContrastTests
{
    [Theory]
    [InlineData(0x00, 21.0)]
    [InlineData(0x76, 4.54)]
    [InlineData(0x77, 4.48)]
    [InlineData(0x99, 2.85)]
    [InlineData(0xFF, 1.0)]
    public void Ratio_OfAGreyOnWhite_IsThePublishedValue(int grey, double published)
    {
        var color = Color.FromRgb((byte)grey, (byte)grey, (byte)grey);
        var ratio = Contrast.Ratio(color, Colors.White);

        Assert.Equal(published, ratio, 2);
        Assert.Equal(ratio, Contrast.Ratio(Colors.White, color), 12);
    }

    [Theory]
    [InlineData(4.499, "4.4:1")]
    [InlineData(4.5, "4.5:1")]
    [InlineData(2.99, "2.9:1")]
    [InlineData(21.0, "21:1")]
    public void Shown_NeverRoundsUp(double ratio, string shown) =>
        Assert.Equal(shown, Contrast.Shown(ratio));

    [Fact]
    public void Paint_HalfBlackOverWhite_IsTheGreyTheScreenShows()
    {
        var layer = Paint.Of(new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)));
        var result = layer.Over(Paint.Of(Brushes.White));

        Assert.False(layer.IsOpaque);
        Assert.True(result.IsOpaque);
        Assert.Equal(Color.FromRgb(0x7F, 0x7F, 0x7F), result.ToColor());
    }

    [Fact]
    public void Paint_BrushOpacityCountsLikeAlpha() =>
        Assert.Equal(Color.FromRgb(0x99, 0x99, 0x99), Paint.Of(new SolidColorBrush(Colors.Black) { Opacity = 0.4 }).Over(Paint.Of(Brushes.White)).ToColor());

    [Fact]
    public void FoldedFindings_FoldsOnlyEqualKeys()
    {
        var findings = new FoldedFindings();

        findings.Add("row", "e1");
        findings.Add(null, "e2");

        Assert.True(findings.TryFold("row"));
        Assert.False(findings.TryFold(null));
        Assert.Equal(["e1 x2", "e2"], findings.Lines());
        Assert.Equal(3, findings.Uses);
    }
}
