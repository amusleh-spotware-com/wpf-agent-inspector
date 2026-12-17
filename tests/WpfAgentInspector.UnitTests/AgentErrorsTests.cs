extern alias agent;

using agent::WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.UnitTests;

public sealed class AgentErrorsTests
{
    [Fact]
    public void Ambiguous_WithMoreMatchesThanShown_SaysHowManyAreNotListed()
    {
        var error = AgentErrors.Ambiguous("ComboBoxItem", ["e1 ComboBoxItem \"UTC-12\"", "e2 ComboBoxItem \"UTC-11\""], 6);

        Assert.Equal("'ComboBoxItem' matches 6 elements:\ne1 ComboBoxItem \"UTC-12\"\ne2 ComboBoxItem \"UTC-11\"\n+4 more not shown", error.Message);
        Assert.DoesNotContain("more not shown", AgentErrors.Ambiguous("Button", ["e1 Button"], 1).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("13000", 13000)]
    [InlineData(null, 0)]
    [InlineData("soon", 0)]
    [InlineData("-5", 0)]
    public void FaultHooks_Milliseconds_ParsesOnlyAWholeNonNegativeNumber(string? text, int expected) =>
        Assert.Equal(TimeSpan.FromMilliseconds(expected), FaultHooks.Milliseconds(text));
}
