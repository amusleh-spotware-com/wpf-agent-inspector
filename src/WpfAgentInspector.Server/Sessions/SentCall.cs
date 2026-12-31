namespace WpfAgentInspector.Server.Sessions;

internal readonly record struct SentCall(string Text, DateTimeOffset At)
{
    private const int LongestValue = 60;

    public static string Describe(string tool, IReadOnlyList<KeyValuePair<string, string>> arguments) =>
        string.Join(' ', [tool, .. arguments.Where(IsShown).Select(static argument => argument.Key + "=" + Clip(argument.Value))]);

    private static bool IsShown(KeyValuePair<string, string> argument) => argument.Key is "element" or "action" or "method" or "button";

    private static string Clip(string value) =>
        (value.Length > LongestValue ? value[..LongestValue] + "…" : value).ReplaceLineEndings(" ");
}
