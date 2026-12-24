using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.IntegrationTests;

public sealed class PixelDifferenceTests
{
    [Fact]
    public void Between_EqualPictures_FindsNoChange()
    {
        var difference = PixelDifference.Between(White(64, 32), White(64, 32));

        Assert.Equal(0, difference.Changed);
        Assert.Equal(2048, difference.Total);
        Assert.Empty(difference.Areas);
    }

    [Fact]
    public void Between_OneChangedBlock_AnswersItsExactBounds()
    {
        var difference = PixelDifference.Between(White(64, 64), WithBlock(White(64, 64), 10, 12, 20, 6));

        Assert.Equal(120, difference.Changed);
        Assert.Equal(new PixelArea(10, 12, 20, 6, 120), Assert.Single(difference.Areas));
    }

    [Fact]
    public void Between_TwoDistantBlocks_AnswersBothLargestFirst()
    {
        var after = WithBlock(WithBlock(White(64, 64), 2, 2, 4, 4), 50, 50, 8, 8);
        var difference = PixelDifference.Between(White(64, 64), after);

        Assert.Equal(80, difference.Changed);
        Assert.Equal([new PixelArea(50, 50, 8, 8, 64), new PixelArea(2, 2, 4, 4, 16)], difference.Areas);
    }

    [Fact]
    public void Between_ChangesInDiagonalNeighbourCells_AreOneArea()
    {
        var after = WithBlock(WithBlock(White(64, 64), 15, 15, 1, 1), 16, 16, 1, 1);

        Assert.Equal(new PixelArea(15, 15, 2, 2, 2), Assert.Single(PixelDifference.Between(White(64, 64), after).Areas));
    }

    [Theory]
    [InlineData(0, 8, 0)]
    [InlineData(0, 9, 1)]
    [InlineData(1, 9, 1)]
    [InlineData(2, 9, 1)]
    [InlineData(3, 8, 0)]
    [InlineData(3, 9, 1)]
    public void Between_AChannelOffByTheTolerance_CountsOnlyAboveIt(int channel, int offset, int expected)
    {
        var after = White(4, 4);

        after.Pixels[channel] = (byte)(0xFF - offset);

        Assert.Equal(expected, PixelDifference.Between(White(4, 4), after).Changed);
    }

    [Fact]
    public void Between_DifferentSizes_ComparesTheCommonTopLeftPart()
    {
        var after = WithBlock(WithBlock(White(20, 12), 3, 4, 1, 1), 15, 5, 2, 2);
        var difference = PixelDifference.Between(White(10, 14), after);

        Assert.Equal(new PixelSize(10, 12), difference.Compared);
        Assert.Equal(new PixelArea(3, 4, 1, 1, 1), Assert.Single(difference.Areas));
    }

    [Fact]
    public void Outline_IsDrawnAroundTheAreaAndLeavesItUntouched()
    {
        var picture = White(32, 32);

        AreaOutline.Draw(picture, new PixelArea(10, 10, 4, 4, 16));

        Assert.Equal([0x23, 0x11, 0xE8, 0xFF], PixelAt(picture, 9, 9));
        Assert.Equal([0x23, 0x11, 0xE8, 0xFF], PixelAt(picture, 15, 15));
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF], PixelAt(picture, 10, 10));
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF], PixelAt(picture, 16, 16));
    }

    [Fact]
    public void Report_WithTwelveAreas_ListsTenAndCountsTheRest()
    {
        var after = Enumerable.Range(0, 12).Aggregate(White(1200, 16), static (picture, index) => WithBlock(picture, index * 100, 0, 2, 2));
        var report = new ComparisonReport(after.Size, after.Size, 1, PixelDifference.Between(White(1200, 16), after));
        var lines = report.Text([.. Enumerable.Repeat("e1 Grid", ComparisonReport.ListedAreas)]).Split('\n');

        Assert.Equal(12, lines.Length);
        Assert.Equal("changed: 0.25% (48 of 19200 pixels) in 12 areas", lines[0]);
        Assert.Equal("0,0 2x2  e1 Grid", lines[1]);
        Assert.StartsWith("+2 smaller areas", lines[11], StringComparison.Ordinal);
    }

    [Fact]
    public void Report_OfOnePixelInMany_NeverRoundsTheChangeToZero()
    {
        var after = WithBlock(White(200, 200), 7, 9, 1, 1);
        var report = new ComparisonReport(after.Size, after.Size, 1, PixelDifference.Between(White(200, 200), after));

        Assert.Equal("changed: <0.01% (1 of 40000 pixels) in 1 area\n7,9 1x1  e1 Grid", report.Text(["e1 Grid"]));
    }

    private static PixelBuffer White(int width, int height) =>
        new([.. Enumerable.Repeat((byte)0xFF, width * height * PixelBuffer.BytesPerPixel)], new PixelSize(width, height));

    private static PixelBuffer WithBlock(PixelBuffer picture, int left, int top, int width, int height)
    {
        for (var y = top; y < top + height; y++)
            picture.Pixels.AsSpan((y * picture.Stride) + (left * PixelBuffer.BytesPerPixel), width * PixelBuffer.BytesPerPixel).Clear();

        return picture;
    }

    private static byte[] PixelAt(PixelBuffer picture, int x, int y) =>
        picture.Pixels.AsSpan((y * picture.Stride) + (x * PixelBuffer.BytesPerPixel), PixelBuffer.BytesPerPixel).ToArray();
}
