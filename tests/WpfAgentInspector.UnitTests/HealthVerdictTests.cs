extern alias agent;

using agent::WpfAgentInspector.Agent.Diagnostics;

namespace WpfAgentInspector.UnitTests;

public sealed class HealthVerdictTests
{
    [Theory]
    [InlineData(1, 99, 60, false, "verdict: ok")]
    [InlineData(1, 340, 60, false, "verdict: UI thread 1 blocked 340 ms (limit 100)")]
    [InlineData(900, 900, 0, true, "verdict: UI thread 1 still blocked after 900 ms (limit 100)")]
    [InlineData(60, 80, 60, false, "verdict: UI thread 1 answers input in 60 ms at the median (limit 50)")]
    [InlineData(1, 20, 12, false, "verdict: UI thread 1 renders 12 fps (limit 30)")]
    public void Of_NamesTheThreadAndTheLimitItBroke(double median, double worst, double framesPerSecond, bool stillBlocked, string expected)
    {
        var thread = new ThreadHealth("UI thread 1", new LatencyFacts(median, worst, 10, stillBlocked), new FrameFacts(framesPerSecond, 20), 100);

        Assert.Equal(expected, HealthVerdict.Of([thread], Process(gen2: 0, gdi: 40), 2));
    }

    [Fact]
    public void Of_NamesGarbageCollectionsAndGdiObjects()
    {
        var verdict = HealthVerdict.Of([], Process(gen2: 5, gdi: 9500), 2);

        Assert.Equal("verdict: 5 gen2 collections in 2 s (limit 1 per second); 9500 GDI objects (limit 9000, Windows stops the app at 10000)", verdict);
    }

    [Fact]
    public void Facts_AnswerTheMedianAndTheWorstSample()
    {
        var facts = LatencyProbe.Facts([5, 1, 340, 2, 3], stillBlocked: false);

        Assert.Equal(new LatencyFacts(3, 340, 5, false), facts);
    }

    private static ProcessHealth Process(int gen2, int gdi) => new(1, 1, new Collections(0, 0, gen2), new NativeObjects(1, gdi, 1, 1));
}
