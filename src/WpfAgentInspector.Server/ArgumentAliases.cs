using System.Text.Json;

namespace WpfAgentInspector.Server;

internal sealed record ArgumentBinding(Dictionary<string, JsonElement> Arguments, string Note);

internal static class ArgumentAliases
{
    private static readonly (string Given, string Declared, string? Tool)[] Table =
    [
        ("root", "element", null),
        ("element", "root", null),
        ("selector", "element", null),
        ("id", "element", null),
        ("limit", "max", null),
        ("count", "max", null),
        ("process", "app", null),
        ("pid", "app", null),
        ("property", "name", "get_property"),
        ("property", "name", "set_property"),
        ("names", "filter", "get_properties"),
    ];

    public static ArgumentBinding? Bind(string tool, JsonElement schema, IDictionary<string, JsonElement> given)
    {
        var declared = schema.GetProperty("properties").EnumerateObject().Select(static property => property.Name).ToList();
        var open = declared.Where(name => !given.ContainsKey(name)).ToList();
        var bound = new Dictionary<string, JsonElement>(given.Count, StringComparer.Ordinal);
        var notes = new List<string>();

        foreach (var (name, value) in given)
        {
            if (declared.Contains(name))
                bound[name] = value;
            else if (Target(tool, open, name) is { } target && bound.TryAdd(target, Shaped(target, value)))
                notes.Add(name + "= as " + target + "=");
            else
                return null;
        }

        return new ArgumentBinding(bound, "read " + string.Join(", ", notes));
    }

    public static string? Target(string tool, IReadOnlyList<string> open, string name)
    {
        var token = Token(name);
        var matches = open.Where(candidate => Token(candidate) == token || Table.Contains((token, candidate, null)) || Table.Contains((token, candidate, tool))).ToList();

        return matches is [var only] ? only : null;
    }

    public static string Token(string name) => string.Concat(name.Where(static letter => letter is not ('-' or '_' or ' '))).ToLowerInvariant();

    private static JsonElement Shaped(string target, JsonElement value) => (target, value.ValueKind) switch
    {
        ("app", JsonValueKind.Number) => JsonSerializer.SerializeToElement(value.GetRawText()),
        ("filter", JsonValueKind.Array) => JsonSerializer.SerializeToElement(string.Join(',', value.EnumerateArray().Select(static entry => entry.ToString()))),
        _ => value,
    };
}
