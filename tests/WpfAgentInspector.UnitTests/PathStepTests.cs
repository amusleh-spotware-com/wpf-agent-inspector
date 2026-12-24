extern alias agent;

using agent::WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.UnitTests;

public sealed class PathStepTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData(".", "")]
    [InlineData("Customer.Name", "Member:Customer Member:Name")]
    [InlineData("Items[0][key].Name", "Member:Items Index:0 Index:key Member:Name")]
    [InlineData("(Validation.Errors)[0].ErrorContent", "Qualified:Validation.Errors Index:0 Member:ErrorContent")]
    [InlineData("Orders/Lines/Price", "Member:Orders CurrentItem: Member:Lines CurrentItem: Member:Price")]
    [InlineData("Items[0", "Member:Items Index:0")]
    public void Parse_SplitsABindingPathIntoItsSteps(string path, string steps) =>
        Assert.Equal(steps, string.Join(' ', PathStep.Parse(path).Select(static step => step.Kind + ":" + step.Text)));

    [Theory]
    [InlineData("CustomerNme", "CustomerName,CustomerId")]
    [InlineData("customer", "CustomerId,CustomerName")]
    [InlineData("Zebra", "")]
    public void ClosestNames_AreRankedByEditDistance(string wanted, string closest) =>
        Assert.Equal(closest, string.Join(',', ClosestNames.Rank(wanted, ["CustomerName", "CustomerId", "Status"])));
}
