using System.Buffers;
using System.Collections.Frozen;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Server.Recording;

internal sealed record ElementTarget(bool Secret, string? Selector)
{
    public static ElementTarget Plain { get; } = new(false, null);

    public static ElementTarget Unknown { get; } = new(true, null);

    public static ElementTarget Parse(AgentReply reply) =>
        reply.Succeeded && reply.Text.Split('\n', 2) is [var kind, var selector]
            ? new ElementTarget(kind is not "plain", selector is { Length: > 0 } ? selector : null)
            : Unknown;
}

internal static class StepBuilder
{
    private const string Unrecorded = "the password text was not recorded";

    private static readonly FrozenSet<string> Tools = FrozenSet.Create(StringComparer.Ordinal, "interact", "send_input", "set_focus", "set_property", "invoke_method", "wait_for", "assert");
    private static readonly FrozenSet<string> Navigation = FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "Enter", "Return", "Tab", "Shift+Tab", "Escape", "Esc");
    private static readonly string[] NamingArguments = ["element", "path", "property", "name", "method"];
    private static readonly SearchValues<string> SecretNames = SearchValues.Create(["password", "passwd", "pwd", "passphrase", "passcode", "secret", "token", "credential", "apikey"], StringComparison.OrdinalIgnoreCase);
    private static readonly SearchValues<string> SignInNames = SearchValues.Create(["signin", "login", "logon", "authenticate"], StringComparison.OrdinalIgnoreCase);

    public static bool IsRecordable(string tool) => Tools.Contains(tool);

    public static bool Records(RecordedStep call) => IsRecordable(call.Tool) && !IsAction(call, "patterns");

    public static bool NeedsTarget(RecordedStep call) =>
        call.Tool is "send_input" || IsAction(call, "set-value") || (call.Argument("element") is { } element && (IsHandle(element) || IsByName(element)));

    public static bool Succeeded(AgentReply reply) => reply.Succeeded && !reply.Text.StartsWith("FAIL ", StringComparison.Ordinal);

    public static RecordedStep Build(RecordedStep call, ElementTarget target)
    {
        var isSecret = target.Secret || NamesASecret(call) || Names(target.Selector, SecretNames);
        var hidden = call.Arguments.Where(pair => Hides(call, pair, isSecret)).Select(static pair => pair.Key).ToHashSet(StringComparer.Ordinal);
        var kept = call.Arguments
            .Where(static pair => pair.Key is not "diff")
            .Select(pair => KeyValuePair.Create(pair.Key, hidden.Contains(pair.Key) ? RecordedStep.Redacted : Stable(pair, target)))
            .ToList();
        var step = call with { Arguments = kept };

        return step with { Blocker = hidden.Count > 0 ? Unrecorded : Unstable(step) };
    }

    public static bool IsHandle(string value) => value is ['e' or 'E', _, ..] && !value.AsSpan(1).ContainsAnyExceptInRange('0', '9');

    private static string Stable(KeyValuePair<string, string> pair, ElementTarget target) =>
        pair.Key is "element" && (IsHandle(pair.Value) || (IsByName(pair.Value) && target.Selector is ['@', ..])) ? target.Selector ?? pair.Value : pair.Value;

    private static bool IsByName(string selector) => selector is not ['"' or '\'', ..] && selector.Contains('#', StringComparison.Ordinal);

    private static string? Unstable(RecordedStep step) =>
        (step.Argument("element"), step.Tool is "set_property" ? step.Argument("value") : step.Argument("dragTo")) switch
        {
            ({ } element, _) when IsHandle(element) => element + " has no selector that survives a restart",
            (_, { } value) when IsHandle(value) => value + " names an element of the recorded process only",
            _ => null,
        };

    private static bool Hides(RecordedStep call, KeyValuePair<string, string> pair, bool secret) => (call.Tool, pair.Key) switch
    {
        ("send_input", "text") => secret,
        ("send_input", "keys") => secret && !OnlyNavigates(pair.Value),
        ("interact", "value") => secret && IsAction(call, "set-value"),
        ("set_property", "value") or ("wait_for" or "assert", "equals") => secret,
        ("invoke_method", "args") => secret || Names(call.Argument("method"), SignInNames),
        _ => false,
    };

    private static bool OnlyNavigates(string keys) => keys.Split(',', StringSplitOptions.TrimEntries).All(Navigation.Contains);

    private static bool NamesASecret(RecordedStep call) =>
        NamingArguments.Any(name => Names(call.Argument(name), SecretNames));

    private static bool Names(string? value, SearchValues<string> words) => value.AsSpan().ContainsAny(words);

    private static bool IsAction(RecordedStep call, string action) =>
        call.Tool is "interact" && string.Equals(call.Argument("action"), action, StringComparison.OrdinalIgnoreCase);
}
