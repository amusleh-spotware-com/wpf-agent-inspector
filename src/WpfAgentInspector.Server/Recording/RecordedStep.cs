namespace WpfAgentInspector.Server.Recording;

internal sealed record RecordedFlow(string App, string? Executable, IReadOnlyList<RecordedStep> Steps);

internal sealed record RecordedStep(string Tool, IReadOnlyList<KeyValuePair<string, string>> Arguments, string? Blocker)
{
    public const string Redacted = "<not recorded>";

    private const char ListSeparator = '\u001F';

    public string? Argument(string name)
    {
        foreach (var (key, value) in Arguments)
        {
            if (string.Equals(key, name, StringComparison.Ordinal))
                return value;
        }

        return null;
    }

    public string Render() => Tool + string.Concat(Arguments.Select(static pair => " " + pair.Key + "=" + Shown(pair.Value)));

    private static string Shown(string value)
    {
        var text = string.Concat(value.Select(Visible));

        return text is not ['"', ..] && text.Contains(' ', StringComparison.Ordinal) ? "\"" + text + "\"" : text;
    }

    private static string Visible(char character) => character switch
    {
        '\n' => "\\n",
        '\r' => "\\r",
        '\t' => "\\t",
        ListSeparator => ",",
        '\u2028' or '\u2029' => " ",
        _ when char.IsControl(character) => " ",
        _ => character.ToString(),
    };
}
