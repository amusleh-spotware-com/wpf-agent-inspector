namespace WpfAgentInspector.Agent.Inspection;

internal static class TextScan
{
    public static bool ContainsIgnoreCase(string text, string fragment) =>
#if NET
        text.Contains(fragment, StringComparison.OrdinalIgnoreCase);
#else
        text.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
#endif

    public static bool ContainsOrdinal(string text, string fragment) =>
#if NET
        text.Contains(fragment, StringComparison.Ordinal);
#else
        text.IndexOf(fragment, StringComparison.Ordinal) >= 0;
#endif

    public static bool EndsWith(string text, char last) => text.Length > 0 && text[text.Length - 1] == last;

    public static bool StartsWith(string text, char first) => text.Length > 0 && text[0] == first;

    public static bool TryParseInteger(string text, int start, int length, out int value) =>
#if NET
        int.TryParse(text.AsSpan(start, length), NumberStyles.None, CultureInfo.InvariantCulture, out value);
#else
        int.TryParse(text.Substring(start, length), NumberStyles.None, CultureInfo.InvariantCulture, out value);
#endif

    public static string Clip(string text, int max) =>
        text.Length <= max ? text : Prefix(text, max) + "…";

    private static string Prefix(string text, int length) =>
#if NET
        new(text.AsSpan(0, length));
#else
        text.Substring(0, length);
#endif
}
