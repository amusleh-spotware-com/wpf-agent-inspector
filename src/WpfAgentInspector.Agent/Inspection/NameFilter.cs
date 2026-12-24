namespace WpfAgentInspector.Agent.Inspection;

internal sealed class NameFilter(string? filter)
{
    private readonly string[] entries = Entries(filter);

    public bool Matches(string name) => entries.Length is 0 || entries.Any(entry => TextScan.ContainsIgnoreCase(name, entry));

    private static string[] Entries(string? filter) => filter?.Split(',') switch
    {
        null => [],
        { Length: 1 } single => single,
        var several => [.. several.Select(static entry => entry.Trim()).Where(static entry => entry.Length > 0)],
    };
}
