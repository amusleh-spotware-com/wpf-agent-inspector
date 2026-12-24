using WpfAgentInspector.Server.Tools;

namespace WpfAgentInspector.UnitTests;

public sealed class InputSpellingTests
{
    [Theory]
    [InlineData("set_value", "set-value")]
    [InlineData("SetValue", "set-value")]
    [InlineData("scrollintoview", "scroll-into-view")]
    [InlineData("add to selection", "add-to-selection")]
    [InlineData("toggle", "toggle")]
    [InlineData("bogus", "bogus")]
    [InlineData(null, null)]
    public void Action_AnySpelling_BecomesTheOneRecordingsKnow(string? given, string? expected) =>
        Assert.Equal(expected, InputSpelling.Action(given));

    [Theory]
    [InlineData("scroll", "page-down", "pagedown")]
    [InlineData("Scroll", "Page_Down", "PageDown")]
    [InlineData("set-value", "page-down", "page-down")]
    [InlineData(null, "a b", "a b")]
    public void Value_IsRespelledForScrollOnly(string? action, string? given, string? expected) =>
        Assert.Equal(expected, InputSpelling.Value(action, given));
}
