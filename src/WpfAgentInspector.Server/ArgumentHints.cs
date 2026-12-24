namespace WpfAgentInspector.Server;

internal static class ArgumentHints
{
    private const string Rule = "rename the argument; an unknown one is never silently ignored, because the call would answer as if it were not there";

    public static string Remedy(string tool, IReadOnlyList<string> declared, IEnumerable<string> given)
    {
        var names = given.ToList();
        var open = declared.Except(names, StringComparer.Ordinal).ToList();
        var hints = names.Except(declared, StringComparer.Ordinal).Select(name => Hint(tool, open, name)).OfType<string>().Distinct(StringComparer.Ordinal).ToList();

        return hints is [] ? Rule : string.Join(' ', hints) + " - " + Rule;
    }

    private static string? Hint(string tool, List<string> open, string name)
    {
        var token = ArgumentAliases.Token(name);

        if (token is "timeout" && open.Contains("timeoutMs"))
            return "timeoutMs= is in milliseconds, e.g. timeoutMs=30000";

        return (ArgumentAliases.Target(tool, open, name) ?? Closest(open, token)) is { } closest ? "did you mean " + closest + "=?" : null;
    }

    private static string? Closest(List<string> open, string token)
    {
        var ranked = open
            .Select(name => (Name: name, Distance: Distance(token, ArgumentAliases.Token(name))))
            .Where(candidate => candidate.Distance <= token.Length / 3)
            .OrderBy(static candidate => candidate.Distance)
            .Take(2)
            .ToList();

        return ranked switch
        {
            [var only] => only.Name,
            [var first, var second] when first.Distance < second.Distance => first.Name,
            _ => null,
        };
    }

    private static int Distance(string left, string right) =>
        Math.Min(left.Length, right.Length) >= 3 && (left.StartsWith(right, StringComparison.Ordinal) || right.StartsWith(left, StringComparison.Ordinal)) ? 1 : Edits(left, right);

    private static int Edits(string left, string right)
    {
        var row = Enumerable.Range(0, right.Length + 1).ToArray();

        for (var line = 1; line <= left.Length; line++)
        {
            var diagonal = row[0];
            row[0] = line;

            for (var column = 1; column <= right.Length; column++)
            {
                var above = row[column];
                row[column] = left[line - 1] == right[column - 1] ? diagonal : 1 + Math.Min(diagonal, Math.Min(above, row[column - 1]));
                diagonal = above;
            }
        }

        return row[^1];
    }
}
