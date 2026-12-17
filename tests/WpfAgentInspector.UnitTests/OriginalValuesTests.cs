extern alias agent;

using System.Windows.Media;
using agent::WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.UnitTests;

public sealed class OriginalValuesTests
{
    [Fact]
    public void TryRestore_PutsBackTheFirstLocalValue_ThenHasNothingLeft()
    {
        var brush = new SolidColorBrush(Colors.Teal);

        OriginalValues.Remember(brush, SolidColorBrush.ColorProperty);
        brush.Color = Colors.Red;
        OriginalValues.Remember(brush, SolidColorBrush.ColorProperty);
        brush.Color = Colors.Blue;

        Assert.True(OriginalValues.TryRestore(brush, SolidColorBrush.ColorProperty));
        Assert.Equal(Colors.Teal, brush.Color);
        Assert.False(OriginalValues.TryRestore(brush, SolidColorBrush.ColorProperty));
    }

    [Fact]
    public void TryRestore_OfAPropertyThatHadNoLocalValue_ClearsIt()
    {
        var brush = new SolidColorBrush();

        OriginalValues.Remember(brush, Brush.OpacityProperty);
        brush.Opacity = 0.25;

        Assert.True(OriginalValues.TryRestore(brush, Brush.OpacityProperty));
        Assert.Equal(System.Windows.DependencyProperty.UnsetValue, brush.ReadLocalValue(Brush.OpacityProperty));
    }

    [Theory]
    [InlineData(null, null, false, "#Save to exist")]
    [InlineData("Width", "300", false, "#Save.Width == 300")]
    [InlineData("Width", null, false, "#Save.Width to be non-null")]
    [InlineData(null, null, true, "#Save to disappear")]
    public void ElementCondition_DescribesWhatIsExpected(string? property, string? expected, bool gone, string description) =>
        Assert.Equal(description, new ElementCondition(property, expected, gone).Describe("#Save"));
}
