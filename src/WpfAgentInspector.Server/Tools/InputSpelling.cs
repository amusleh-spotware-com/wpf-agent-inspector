using System.Collections.Frozen;

namespace WpfAgentInspector.Server.Tools;

internal static class InputSpelling
{
    private static readonly FrozenDictionary<string, string> Hyphenated =
        new[] { "add-to-selection", "remove-from-selection", "scroll-into-view", "set-value", "set-range" }.ToFrozenDictionary(Bare, StringComparer.OrdinalIgnoreCase);

    public static string? Action(string? given) => given is null ? null : Hyphenated.GetValueOrDefault(Bare(given), given);

    public static string? Value(string? action, string? value) =>
        value is not null && string.Equals(action, "scroll", StringComparison.OrdinalIgnoreCase) ? Bare(value) : value;

    private static string Bare(string text) =>
        text.Replace("-", string.Empty, StringComparison.Ordinal).Replace("_", string.Empty, StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal);
}
