namespace WpfAgentInspector.Server.Recording;

internal static class FlaUiCheck
{
    private const string AssertTimeout = "2000";
    private const string WaitTimeout = "5000";

    public static string? Statement(RecordedStep step)
    {
        var timeout = step.Tool is "assert" ? AssertTimeout : step.Argument("timeoutMs") ?? WaitTimeout;

        return Expectation(step) is { } expectation ? "Check(() => " + expectation + ", " + FlaUiSelector.Literal(step.Render()) + ", " + timeout + ");" : null;
    }

    private static string? Expectation(RecordedStep step)
    {
        var selector = step.Argument("element");

        if (FlaUiSelector.Look(selector) is not { } look)
            return null;

        if (step.Argument("gone") is not null)
            return selector is ['@' or '#', ..] ? look + " is null" : null;

        if (step.Argument("property") is not { } property)
            return look + " is not null";

        return step.Argument("equals") is { } expected && Comparison(property, expected) is { } comparison ? look + " is { } found && " + comparison : null;
    }

    private static string? Comparison(string property, string expected) => property switch
    {
        "Text" or "Content" or "Header" or "Title" => "Text(found) == " + FlaUiSelector.Literal(expected),
        "IsEnabled" => Flag(expected, "found.IsEnabled", "!found.IsEnabled"),
        "IsChecked" => Flag(expected, "found.Patterns.Toggle.Pattern.ToggleState.Value == ToggleState.On", "found.Patterns.Toggle.Pattern.ToggleState.Value == ToggleState.Off"),
        _ => null,
    };

    private static string? Flag(string expected, string whenTrue, string whenFalse) => expected.ToUpperInvariant() switch
    {
        "TRUE" => whenTrue,
        "FALSE" => whenFalse,
        _ => null,
    };
}
