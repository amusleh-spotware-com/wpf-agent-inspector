using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Hosting;

internal static class CallArguments
{
    private const int MaxArguments = 5;
    private const int MaxValue = 60;

    private static readonly string[] PrivateNames = ["text", "value", "args", "keys", "equals"];
    private static readonly string[] PrivateWords = ["password", "token"];

    public static string Render(IReadOnlyList<KeyValuePair<string, string>> arguments)
    {
        var given = arguments.Where(static argument => argument.Value.Length > 0).ToList();

        if (given.Count is 0)
            return string.Empty;

        var shown = given.Take(MaxArguments).Select(static argument => argument.Key + "=" + Shown(argument.Key, argument.Value)).ToList();

        if (given.Count > MaxArguments)
            shown.Add("+" + (given.Count - MaxArguments).ToString(CultureInfo.InvariantCulture) + " more");

        return " (" + string.Join(", ", shown) + ")";
    }

    private static string Shown(string name, string value) =>
        IsPrivate(name)
            ? "(" + value.Length.ToString(CultureInfo.InvariantCulture) + " chars)"
            : TextScan.Clip(OneLine(value), MaxValue);

    private static bool IsPrivate(string name) =>
        PrivateNames.Contains(name, StringComparer.OrdinalIgnoreCase) || PrivateWords.Any(word => TextScan.ContainsIgnoreCase(name, word));

    private static string OneLine(string value) =>
        value.Replace(CommandArguments.ListSeparator, ',').Replace('\r', ' ').Replace('\n', ' ');
}
