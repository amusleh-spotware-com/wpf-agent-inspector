extern alias agent;

using agent::WpfAgentInspector.Agent.Diagnostics;

namespace WpfAgentInspector.UnitTests;

public sealed class HttpReadingTests
{
    [Fact]
    public void ToLine_ARunningRequest_HasItsStartNumberOnly()
    {
        var line = new HttpReading(new HttpExchange(5, "GET http://a/slow"), null).ToLine();

        Assert.Equal(new LogLine(5, line.Utc, "GET http://a/slow running", line.Detail), line);
    }

    [Theory]
    [InlineData(200, null, "200", "200 4021ms")]
    [InlineData(null, "IOException: gone", "failed: IOException: gone", "failed after 4021ms: IOException: gone")]
    [InlineData(null, null, "canceled", "canceled after 4021ms")]
    public void ToLine_AnEndedRequest_HasTheNumberOfItsEndAndRemembersItsStart(int? status, string? error, string text, string detail)
    {
        var line = new HttpReading(new HttpExchange(5, "GET http://a/slow"), new HttpOutcome(9, status, error, TimeSpan.FromMilliseconds(4021))).ToLine();

        Assert.Equal(new LogLine(9, line.Utc, "GET http://a/slow " + text, "GET http://a/slow " + detail, 5), line);
    }
}
