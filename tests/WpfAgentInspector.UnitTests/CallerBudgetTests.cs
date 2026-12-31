extern alias agent;

using System.Diagnostics;
using agent::WpfAgentInspector.Agent.Diagnostics;

namespace WpfAgentInspector.UnitTests;

public sealed class CallerBudgetTests
{
    [Fact]
    public void Allows_InOneSecond_TheFirst250Changes_ThenEvery100th()
    {
        var budget = new CallerBudget();

        var read = Enumerable.Range(1, 1000).Where(_ => budget.Allows(7)).ToList();

        Assert.Equal([.. Enumerable.Range(1, 250), 300, 400, 500, 600, 700, 800, 900, 1000], read);
    }

    [Fact]
    public void Allows_StartsAgain_OnlyWhenAWholeSecondHasPassed()
    {
        var budget = new CallerBudget();

        Assert.Equal(250, Enumerable.Range(1, 260).Count(_ => budget.Allows(0)));
        Assert.False(budget.Allows(Stopwatch.Frequency - 1));
        Assert.True(budget.Allows(Stopwatch.Frequency));
    }

    [Fact]
    public void Read_PastTheBudget_SaysSkipped_InsteadOfAnEarlierCaller()
    {
        var budget = new CallerBudget();

        var read = Enumerable.Range(1, 1000).Select(_ => budget.Read()).ToList();

        Assert.StartsWith(" by CallerBudgetTests.Read_PastTheBudget", read[0], StringComparison.Ordinal);
        Assert.Contains(" caller=skipped", read);
        Assert.All(read, static text => Assert.True(text is " caller=skipped" || text.StartsWith(" by CallerBudgetTests.Read_PastTheBudget", StringComparison.Ordinal), text));
    }
}
