namespace WpfAgentInspector.Server.Recording;

internal static class FlaUiStep
{
    private static readonly string[] Untranslated = ["wheel", "dragTo"];

    public static string? Statement(RecordedStep step) => step switch
    {
        { Blocker: not null } => null,
        { Tool: "interact" } => Interact(step),
        { Tool: "send_input" } => Input(step),
        { Tool: "set_focus" } => Focus(step),
        { Tool: "wait_for" or "assert" } => FlaUiCheck.Statement(step),
        _ => null,
    };

    public static bool IsOs(RecordedStep step) => string.Equals(step.Argument("mode"), "os", StringComparison.OrdinalIgnoreCase);

    private static string? Focus(RecordedStep step) => Found(step) is { } element ? element + ".Focus();" : null;

    private static string? Interact(RecordedStep step)
    {
        var action = step.Argument("action") ?? "click";

        if (Found(step) is not { } element)
            return null;

        if (action.ToUpperInvariant() is "CLICK" or "INVOKE")
            return Click(element);

        return FlaUiPattern.Call(action, step.Argument("value")) is { } call ? element + ".Patterns." + call + ";" : null;
    }

    private static string? Input(RecordedStep step)
    {
        var element = Found(step);
        var isLost = element is null && step.Argument("element") is not null;
        string?[] parts = [Clicked(element, step), Typed(element, step.Argument("text")), FlaUiKeys.Pressed(element, step)];

        return isLost || parts.Contains(null) || Untranslated.Any(name => step.Argument(name) is not null) ? null : string.Join(' ', parts.Where(static part => part is { Length: > 0 }));
    }

    private static string Typed(string? element, string? text) => (element, text) switch
    {
        (_, null) => string.Empty,
        (null, _) => "Keyboard.Type(" + FlaUiSelector.Literal(text) + ");",
        _ => "Enter(" + element + ", " + FlaUiSelector.Literal(text) + ");",
    };

    private static string? Clicked(string? element, RecordedStep step) => (element, IsOs(step), step.Argument("click")?.ToUpperInvariant()) switch
    {
        (_, _, null) => string.Empty,
        (null, _, _) => null,
        (_, false, "LEFT") => Click(element),
        (_, _, "LEFT") => element + ".Click();",
        (_, _, "RIGHT") => element + ".RightClick();",
        (_, _, "DOUBLE") => element + ".DoubleClick();",
        _ => null,
    };

    private static string Click(string element) => "Click(" + element + ");";

    private static string? Found(RecordedStep step) => FlaUiSelector.Find(step.Argument("element"));
}
