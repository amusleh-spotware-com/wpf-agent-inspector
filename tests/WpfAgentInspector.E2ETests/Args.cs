namespace WpfAgentInspector.E2ETests;

internal static class Args
{
    public static Dictionary<string, object?> Of(params (string Name, object? Value)[] pairs) =>
        pairs.ToDictionary(static pair => pair.Name, static pair => pair.Value, StringComparer.Ordinal);
}
