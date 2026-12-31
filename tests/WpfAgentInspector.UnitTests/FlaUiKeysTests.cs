using WpfAgentInspector.Server.Recording;

namespace WpfAgentInspector.UnitTests;

public sealed class FlaUiKeysTests
{
    private const string Found = "Find(cf => cf.ByAutomationId(\"A\"))";
    private const string Done = " Wait.UntilInputIsProcessed();";

    [Theory]
    [InlineData("Tab", "wpf", "Keyboard.Type(VirtualKeyShort.TAB);")]
    [InlineData("enter, End", "wpf", "Keyboard.Type(VirtualKeyShort.ENTER); Keyboard.Type(VirtualKeyShort.END);")]
    [InlineData("Esc,PageDown,Backspace,F5", "wpf", "Keyboard.Type(VirtualKeyShort.ESCAPE); Keyboard.Type(VirtualKeyShort.NEXT); Keyboard.Type(VirtualKeyShort.BACK); Keyboard.Type(VirtualKeyShort.F5);")]
    [InlineData("Ctrl+S", "os", "Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_S);")]
    [InlineData("Ctrl+Shift+F10", "os", "Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.SHIFT, VirtualKeyShort.F10);")]
    [InlineData("a,1,D2,NumPad3", "os", "Keyboard.Type(VirtualKeyShort.KEY_A); Keyboard.Type(VirtualKeyShort.KEY_1); Keyboard.Type(VirtualKeyShort.KEY_2); Keyboard.Type(VirtualKeyShort.NUMPAD3);")]
    public void Statement_KeysOnAnElement_FocusItAndPressThem(string keys, string mode, string presses) =>
        Assert.Equal(Found + ".Focus(); " + presses + Done, FlaUiStep.Statement(Call(("element", "#A"), ("keys", keys), ("mode", mode))));

    [Theory]
    [InlineData("Tab,VolumeUp", "os")]
    [InlineData("OemPlus", "os")]
    [InlineData("Tab,Ctrl+S", "wpf")]
    [InlineData("Shift+Tab", "wpf")]
    [InlineData("a", "wpf")]
    [InlineData("Tab, ", "wpf")]
    [InlineData(",", "os")]
    public void Statement_WithOneKeyItCannotProve_WritesNoneOfThem(string keys, string mode) =>
        Assert.Null(FlaUiStep.Statement(Call(("element", "#A"), ("keys", keys), ("mode", mode))));

    [Theory]
    [InlineData("Ctrl+S", "wpf", "record it with mode=os: inside the app these keys only raise key events or run a key binding")]
    [InlineData("VolumeUp", "wpf", null)]
    [InlineData("VolumeUp", "os", null)]
    public void Hint_NamesOsMode_OnlyWhereItWouldExportTheStep(string keys, string mode, string? expected) =>
        Assert.Equal(expected, FlaUiKeys.Hint(Call(("element", "#A"), ("keys", keys), ("mode", mode))));

    [Fact]
    public void Statement_KeysWithoutAnElement_GoToTheFocusedOne() =>
        Assert.Equal("Keyboard.Type(VirtualKeyShort.TAB);" + Done, FlaUiStep.Statement(Call(("keys", "Tab"))));

    [Fact]
    public void Statement_KeysAfterText_AreTypedIntoTheSameElement() =>
        Assert.Equal("Enter(" + Found + ", \"x\"); Keyboard.Type(VirtualKeyShort.TAB);" + Done, FlaUiStep.Statement(Call(("element", "#A"), ("text", "x"), ("keys", "Tab"))));

    [Theory]
    [InlineData("left", "wpf", "Click(" + Found + "); " + Found + ".Focus(); ")]
    [InlineData("left", "os", Found + ".Click(); ")]
    [InlineData("right", "wpf", Found + ".RightClick(); ")]
    public void Statement_KeysAfterAClick_FocusTheElementOnlyWhereTheRecordedCallDid(string click, string mode, string before) =>
        Assert.Equal(before + "Keyboard.Type(VirtualKeyShort.DOWN);" + Done, FlaUiStep.Statement(Call(("element", "#A"), ("keys", "Down"), ("click", click), ("mode", mode))));

    private static RecordedStep Call(params (string Name, string Value)[] arguments) =>
        new("send_input", [.. arguments.Select(static pair => KeyValuePair.Create(pair.Name, pair.Value))], null);
}
