using System.Windows.Input;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal readonly record struct KeyChord(ModifierKeys Modifiers, Key Key)
{
    private static readonly KeyConverter Converter = new();

    public static IReadOnlyList<KeyChord> ParseAll(string text) =>
        [.. text.Split([',', CommandArguments.ListSeparator], StringSplitOptions.RemoveEmptyEntries).Select(static chord => Parse(chord.Trim()))];

    public static KeyChord Parse(string text)
    {
        var parts = text.Split('+');
        var modifiers = ModifierKeys.None;

        for (var index = 0; index < parts.Length - 1; index++)
            modifiers |= Modifier(parts[index].Trim());

        return new KeyChord(modifiers, KeyOf(parts[parts.Length - 1].Trim()));
    }

    public override string ToString() =>
        (Modifiers is ModifierKeys.None ? string.Empty : Modifiers.ToString().Replace(", ", "+") + "+") + Key;

    private static ModifierKeys Modifier(string name) => name.ToUpperInvariant() switch
    {
        "CTRL" or "CONTROL" => ModifierKeys.Control,
        "SHIFT" => ModifierKeys.Shift,
        "ALT" => ModifierKeys.Alt,
        "WIN" or "WINDOWS" => ModifierKeys.Windows,
        _ => throw AgentErrors.Invalid("keys", name, "a modifier: Ctrl, Shift, Alt or Win"),
    };

    private static Key KeyOf(string name)
    {
        var normalized = name.ToUpperInvariant() switch
        {
            "ESC" => "Escape",
            "DEL" => "Delete",
            "RETURN" => "Enter",
            "SPACEBAR" => "Space",
            var digit when digit.Length is 1 && char.IsDigit(digit[0]) => "D" + digit,
            _ => name,
        };

        try
        {
            return Converter.ConvertFromInvariantString(normalized) is Key key ? key : throw AgentErrors.Invalid("keys", name, "a key name");
        }
        catch (Exception exception) when (exception is NotSupportedException or ArgumentException or FormatException)
        {
            throw AgentErrors.Invalid("keys", name, "a key name such as Enter, Tab, F5, A or Down");
        }
    }
}
