extern alias agent;

using System.Windows.Input;
using agent::WpfAgentInspector.Agent.Hosting;
using agent::WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.UnitTests;

public sealed class AgentParsingTests
{
    [Theory]
    [InlineData("Button", "Button", null, null, null, null)]
    [InlineData("#Save", null, "Save", null, null, null)]
    [InlineData("@NameInput", null, null, "NameInput", null, null)]
    [InlineData("TextBox#NameBox", "TextBox", "NameBox", null, null, null)]
    [InlineData("Button[2]", "Button", null, null, null, 2)]
    [InlineData("\"Save it\"", null, null, null, "Save it", null)]
    [InlineData("'Save'", null, null, null, "Save", null)]
    public void ElementQuery_ParsesEverySelectorShape(string selector, string? type, string? name, string? automationId, string? text, int? index) =>
        Assert.Equal(new ElementQuery(type, name, automationId, text, index), ElementQuery.Parse(selector));

    [Theory]
    [InlineData("e12", true, 12)]
    [InlineData("E7", true, 7)]
    [InlineData("e", false, 0)]
    [InlineData("elephant", false, 0)]
    public void Handles_ParseOnlyElementIds(string text, bool parsed, int id)
    {
        Assert.Equal(parsed, Handles.TryParse(text, out var value));
        Assert.Equal(id, value);
    }

    [Fact]
    public void Handles_GiveOneObjectOneStableId()
    {
        var target = new object();
        var id = Handles.IdOf(target);

        Assert.Equal(id, Handles.IdOf(target));
        Assert.Same(target, Handles.Find(id));
        Assert.NotEqual(id, Handles.IdOf(new object()));
    }

    [Theory]
    [InlineData("Ctrl+S", ModifierKeys.Control, Key.S)]
    [InlineData("Ctrl+Shift+F10", ModifierKeys.Control | ModifierKeys.Shift, Key.F10)]
    [InlineData("Enter", ModifierKeys.None, Key.Enter)]
    [InlineData("Esc", ModifierKeys.None, Key.Escape)]
    [InlineData("Alt+1", ModifierKeys.Alt, Key.D1)]
    public void KeyChord_ParsesChords(string text, ModifierKeys modifiers, Key key) =>
        Assert.Equal(new KeyChord(modifiers, key), KeyChord.Parse(text));

    [Fact]
    public void KeyChord_UnknownKeyOrModifier_IsRefused()
    {
        Assert.Throws<AgentException>(static () => KeyChord.Parse("Hyper+S"));
        Assert.Throws<AgentException>(static () => KeyChord.Parse("NoSuchKey"));
    }

    [Fact]
    public void CommandArguments_ReadTypedValuesAndClampIntegers()
    {
        var arguments = new CommandArguments([new("depth", "999"), new("all", "true"), new("x", "1.5"), new("args", "a\u001Fb")]);

        Assert.Equal(20, arguments.Integer("depth", 5, 0, 20));
        Assert.True(arguments.Flag("all"));
        Assert.Equal(1.5, arguments.Number("x"));
        Assert.Equal(["a", "b"], arguments.List("args"));
        Assert.Throws<AgentException>(() => arguments.Required("missing"));
    }

    [Fact]
    public void ValueText_FormatsValuesForAgents()
    {
        Assert.Equal("null", ValueText.Format(null));
        Assert.Equal("\"a\\nb\"", ValueText.Format("a\nb"));
        Assert.Equal("1.5", ValueText.Format(1.5));
        Assert.Equal("{x:Type String}", ValueText.Format(typeof(string)));
        Assert.Equal("List<Int32> (Count=2)", ValueText.Format(new List<int> { 1, 2 }));
        Assert.Equal("#FF0078D4", ValueText.Format(System.Windows.Media.Color.FromRgb(0x00, 0x78, 0xD4)));
    }
}
