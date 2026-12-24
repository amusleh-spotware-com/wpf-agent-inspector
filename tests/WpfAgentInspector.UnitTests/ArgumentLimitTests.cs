extern alias agent;

using agent::WpfAgentInspector.Agent.Hosting;
using agent::WpfAgentInspector.Agent.Inspection;
using WpfAgentInspector.Server.Tools;

namespace WpfAgentInspector.UnitTests;

public sealed class ArgumentLimitTests
{
    [Theory]
    [InlineData("120000", 60000, "done\nmax=120000 capped at 60000")]
    [InlineData("-5", 1, "done\nmax=-5 raised to 1")]
    [InlineData("60000", 60000, "done")]
    [InlineData("1", 1, "done")]
    public void Integer_OutsideItsRange_IsLimitedAndNoted(string given, int used, string answer)
    {
        var arguments = new CommandArguments([new("max", given)]);

        Assert.Equal(used, arguments.Integer("max", 50, 1, 60000));
        Assert.Equal(answer, arguments.WithLimits("done"));
    }

    [Fact]
    public void Integer_TwoLimitedArgumentsAndADefault_AreNotedOnOneLine()
    {
        var arguments = new CommandArguments([new("max", "9"), new("depth", "-1")]);

        Assert.Equal(5, arguments.Integer("max", 1, 1, 5));
        Assert.Equal(0, arguments.Integer("depth", 12, 0, 20));
        Assert.Equal(12, arguments.Integer("since", 12, 0, 5));
        Assert.Equal("x\nmax=9 capped at 5, depth=-1 raised to 0", arguments.WithLimits("x"));
    }

    [Theory]
    [InlineData(null, "Width", true)]
    [InlineData("wid", "ActualWidth", true)]
    [InlineData("wid", "Height", false)]
    [InlineData("Width, height", "ActualHeight", true)]
    [InlineData("Width,,Height", "Margin", false)]
    public void NameFilter_MatchesWhenAnyEntryIsContained(string? filter, string name, bool matches) =>
        Assert.Equal(matches, new NameFilter(filter).Matches(name));

    [Theory]
    [InlineData("scroll_into_view", "scrollintoview")]
    [InlineData("scrollIntoView", "scrollintoview")]
    [InlineData("page-down", "pagedown")]
    [InlineData("Page Down", "pagedown")]
    [InlineData("up", "up")]
    public void Tokens_Normalize_DropsCaseAndSeparators(string given, string expected) =>
        Assert.Equal(expected, Tokens.Normalize(given));

    [Theory]
    [InlineData(null, 90_000)]
    [InlineData(-1, 90_000)]
    [InlineData(5_000, 95_000)]
    [InlineData(300_000, 390_000)]
    [InlineData(int.MaxValue, 390_000)]
    public void CallDeadline_GrowsWithTheRequestedTimeout(int? timeoutMs, int expectedMs) =>
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), CallDeadline.For(new ToolArguments().Add("element", "#Save").Add("timeoutMs", timeoutMs)));
}
