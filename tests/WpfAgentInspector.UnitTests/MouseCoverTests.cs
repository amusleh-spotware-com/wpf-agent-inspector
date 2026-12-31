extern alias agent;

using agent::WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.UnitTests;

public sealed class MouseCoverTests
{
    [Theory]
    [InlineData("click", true)]
    [InlineData("toggle", true)]
    [InlineData("expand", true)]
    [InlineData("add-to-selection", true)]
    [InlineData("scroll-into-view", false)]
    [InlineData("set-value", false)]
    [InlineData("scroll", false)]
    [InlineData("close", false)]
    [InlineData("patterns", false)]
    public void Matters_OnlyForTheActionsAUserDoesWithAClick(string action, bool expected) =>
        Assert.Equal(expected, MouseCover.Matters(action));
}
