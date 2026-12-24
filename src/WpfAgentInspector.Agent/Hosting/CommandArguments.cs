namespace WpfAgentInspector.Agent.Hosting;

internal sealed class CommandArguments(IReadOnlyList<KeyValuePair<string, string>> values)
{
    public const char ListSeparator = '\u001F';

    private List<string>? limits;

    public string? Text(string name)
    {
        foreach (var pair in values)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
                return pair.Value;
        }

        return null;
    }

    public string Required(string name) => Text(name) is { Length: > 0 } value ? value : throw AgentErrors.Missing(name);

    public int Integer(string name, int fallback, int minimum, int maximum) =>
        Text(name) is { Length: > 0 } text
            ? int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? Limited(name, value, Math.Min(Math.Max(value, minimum), maximum))
                : throw AgentErrors.Invalid(name, text, "an integer")
            : fallback;

    public double? Number(string name) =>
        Text(name) is { Length: > 0 } text
            ? double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw AgentErrors.Invalid(name, text, "a number")
            : null;

    public bool Flag(string name) =>
        Text(name) is { Length: > 0 } text && (text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1");

    public IReadOnlyList<string> List(string name) =>
        Text(name) is { Length: > 0 } text ? text.Split(ListSeparator) : [];

    public string WithLimits(string text) => limits is null ? text : text + "\n" + string.Join(", ", limits);

    private int Limited(string name, int asked, int used)
    {
        if (asked != used)
            (limits ??= []).Add(name + "=" + asked.ToString(CultureInfo.InvariantCulture) + (asked > used ? " capped at " : " raised to ") + used.ToString(CultureInfo.InvariantCulture));

        return used;
    }
}
