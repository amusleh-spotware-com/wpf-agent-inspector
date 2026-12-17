using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Server.Tools;

public sealed class ToolArguments
{
    private const char ListSeparator = '\u001F';

    private readonly List<KeyValuePair<string, string>> pairs = [with(8)];

    internal IReadOnlyList<KeyValuePair<string, string>> Pairs => pairs;

    public ToolArguments Add(string name, string? value)
    {
        if (value is { Length: > 0 })
            pairs.Add(new KeyValuePair<string, string>(name, value));

        return this;
    }

    public ToolArguments Add(string name, int? value) => value is { } number ? Add(name, number.ToString(CultureInfo.InvariantCulture)) : this;

    public ToolArguments Add(string name, double? value) => value is { } number ? Add(name, number.ToString("R", CultureInfo.InvariantCulture)) : this;

    public ToolArguments Add(string name, bool value) => value ? Add(name, "true") : this;

    public ToolArguments Add(string name, string[]? values) => values is { Length: > 0 } ? Add(name, string.Join(ListSeparator, values)) : this;

    internal static string Pipe(int processId) => ProtocolInfo.PipeName(processId);
}
