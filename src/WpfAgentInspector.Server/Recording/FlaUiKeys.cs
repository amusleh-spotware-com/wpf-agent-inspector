using System.Collections.Frozen;

namespace WpfAgentInspector.Server.Recording;

internal static class FlaUiKeys
{
    private const string Constant = "VirtualKeyShort.";

    private static readonly FrozenDictionary<string, string> Modifiers = Table([["CONTROL", "Ctrl"], ["SHIFT"], ["ALT"], ["LWIN", "Win", "Windows"]]);

    private static readonly FrozenDictionary<string, string> Plain = Table(
    [
        ["ENTER", "Return"], ["TAB"], ["ESCAPE", "Esc"], ["SPACE", "Spacebar"], ["BACK", "Backspace", "Bksp", "Bs"], ["DELETE", "Del"], ["INSERT", "Ins"],
        ["HOME"], ["END"], ["PRIOR", "PageUp", "PgUp"], ["NEXT", "PageDown", "PgDn"], ["LEFT"], ["UP"], ["RIGHT"], ["DOWN"],
        .. Enumerable.Range(1, 24).Where(static number => number is not 10).Select(static number => (string[])["F" + number.ToString(CultureInfo.InvariantCulture)]),
    ]);

    public static string? Pressed(string? element, RecordedStep step)
    {
        if (step.Argument("keys") is not { } keys)
            return string.Empty;

        var chords = keys.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(chord => Press(chord, FlaUiStep.IsOs(step))).ToList();

        return chords is [] || chords.Contains(null) ? null : Focused(element, step) + string.Join(' ', chords) + " Wait.UntilInputIsProcessed();";
    }

    public static string? Hint(RecordedStep step) =>
        step.Argument("keys") is not null && !FlaUiStep.IsOs(step) && FlaUiStep.Statement(AsOs(step)) is not null
            ? "record it with mode=os: inside the app these keys only raise key events or run a key binding"
            : null;

    private static RecordedStep AsOs(RecordedStep step) =>
        step with { Arguments = [.. step.Arguments.Where(static pair => pair.Key is not "mode"), KeyValuePair.Create("mode", "os")] };

    private static string Focused(string? element, RecordedStep step) =>
        element is not null && step.Argument("text") is null && (FlaUiStep.IsOs(step), step.Argument("click")?.ToUpperInvariant()) is (_, null) or (false, "LEFT")
            ? element + ".Focus(); "
            : string.Empty;

    private static string? Press(string chord, bool isOs) => chord.Split('+', StringSplitOptions.TrimEntries) switch
    {
        [var key] when (isOs ? Real(key) : Plain.GetValueOrDefault(key)) is { } name => "Keyboard.Type(" + Constant + name + ");",
        [.. var held, var key] when isOs && held.All(Modifiers.ContainsKey) && Real(key) is { } name =>
            "Keyboard.TypeSimultaneously(" + string.Concat(held.Select(static modifier => Constant + Modifiers[modifier] + ", ")) + Constant + name + ");",
        _ => null,
    };

    private static string? Real(string key) => key.ToUpperInvariant() switch
    {
        [(>= 'A' and <= 'Z') or (>= '0' and <= '9')] character => "KEY_" + character,
        ['D', >= '0' and <= '9' and var digit] => "KEY_" + digit,
        ['N', 'U', 'M', 'P', 'A', 'D', >= '0' and <= '9'] pad => pad,
        "F10" and var function => function,
        _ => Plain.GetValueOrDefault(key),
    };

    private static FrozenDictionary<string, string> Table(string[][] rows) =>
        rows.SelectMany(static row => row.Select(spelling => KeyValuePair.Create(spelling, row[0]))).ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
}
