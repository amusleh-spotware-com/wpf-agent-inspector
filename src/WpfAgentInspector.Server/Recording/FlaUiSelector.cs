using System.Text.Encodings.Web;
using System.Text.Json;

namespace WpfAgentInspector.Server.Recording;

internal static class FlaUiSelector
{
    private static readonly JsonSerializerOptions Escaping = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Literal(string text) => JsonSerializer.Serialize(text, Escaping);

    public static string? Find(string? selector) => Condition(selector) is { } condition ? "Find(cf => " + condition + ")" : null;

    public static string? Look(string? selector) => Condition(selector) is { } condition ? "Look(cf => " + condition + ")" : null;

    public static string? Condition(string? selector) => selector switch
    {
        null => null,
        ['"' or '\'', .., var last] when last == selector[0] => "cf.ByName(" + Literal(selector[1..^1]) + ")",
        [.., ']'] => null,
        ['@' or '#', ..] => ById(selector[1..]),
        _ when StepBuilder.IsHandle(selector) => null,
        _ when selector.AsSpan().IndexOfAny('#', '@') is > 0 and var marker => ByType(selector[..marker]) + ".And(" + ById(selector[(marker + 1)..]) + ")",
        _ => ByType(selector),
    };

    private static string ById(string id) => "cf.ByAutomationId(" + Literal(id) + ")";

    private static string ByType(string type) => "cf.ByClassName(" + Literal(type) + ")";
}
