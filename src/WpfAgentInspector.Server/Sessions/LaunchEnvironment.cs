namespace WpfAgentInspector.Server.Sessions;

internal sealed record LaunchVariable(string Name, string Value)
{
    public bool Removed => Value.Length is 0;
}

internal static class LaunchEnvironment
{
    private const string StartupHooks = "DOTNET_STARTUP_HOOKS";

    public static List<LaunchVariable> Parse(IReadOnlyList<string>? entries) =>
        [.. (entries ?? []).Select(Variable).GroupBy(static variable => variable.Name, StringComparer.OrdinalIgnoreCase).Select(static same => same.Last())];

    public static void Apply(IDictionary<string, string?> environment, IReadOnlyList<LaunchVariable> variables)
    {
        foreach (var variable in variables)
        {
            if (variable.Removed)
                environment.Remove(variable.Name);
            else
                environment[variable.Name] = variable.Value;
        }
    }

    public static void AddHook(IDictionary<string, string?> environment, string agent) =>
        environment[StartupHooks] = environment.TryGetValue(StartupHooks, out var existing) && existing is { Length: > 0 } ? existing + Path.PathSeparator + agent : agent;

    public static string Describe(IReadOnlyList<LaunchVariable> variables) =>
        variables.Count is 0 ? string.Empty : "\nenv: " + string.Join(", ", variables.Select(static variable => variable.Name + (variable.Removed ? " removed" : " set")));

    private static LaunchVariable Variable(string entry, int index)
    {
        var separator = entry.IndexOf('=', StringComparison.Ordinal);

        return separator > 0 && !string.IsNullOrWhiteSpace(entry[..separator])
            ? new LaunchVariable(entry[..separator], entry[(separator + 1)..])
            : throw new ServerException("InvalidArgument", "env entry " + (index + 1).ToString(CultureInfo.InvariantCulture) + (separator < 0 ? " has no '='" : " has no name before '='"), "pass each variable as NAME=value, e.g. env=[\"MY_FLAG=1\"]; NAME= removes a variable");
    }
}
