extern alias agent;

using agent::WpfAgentInspector.Agent.Hosting;
using agent::WpfAgentInspector.Protocol;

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

    [Fact]
    public void From_AnUnexpectedException_NamesTheCommandAndItsArguments()
    {
        var request = new AgentRequest(1, "get_property", [new("element", "e12"), new("name", "Text")]);
        var error = AgentErrors.From(new InvalidOperationException("boom"), request);

        Assert.Equal("Internal", error.Code);
        Assert.Equal("get_property failed: InvalidOperationException: boom (element=e12, name=Text)", error.Message);
        Assert.StartsWith("report it at https://github.com/", error.Remedy, StringComparison.Ordinal);
    }

    [Fact]
    public void From_AnyOtherError_IsLeftAsItWas()
    {
        var request = new AgentRequest(1, "get_property", [new("element", "e12")]);
        var missing = AgentErrors.Missing("name");

        Assert.Same(missing, AgentErrors.From(missing, request));
        Assert.Equal(AgentErrors.UiBusy().Render(), AgentErrors.From(new TimeoutException(), request).Render());
    }

    [Theory]
    [InlineData("13000", 13000)]
    [InlineData(null, 0)]
    [InlineData("soon", 0)]
    [InlineData("-5", 0)]
    public void FaultHooks_Milliseconds_ParsesOnlyAWholeNonNegativeNumber(string? text, int expected) =>
        Assert.Equal(TimeSpan.FromMilliseconds(expected), FaultHooks.Milliseconds(text));
}
