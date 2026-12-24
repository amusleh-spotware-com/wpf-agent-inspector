using System.Collections.Frozen;

namespace WpfAgentInspector.Server.Recording;

internal static class FlaUiPattern
{
    private static readonly FrozenDictionary<string, string> Calls = new Dictionary<string, string>
    {
        ["toggle"] = "Toggle.Pattern.Toggle()",
        ["expand"] = "ExpandCollapse.Pattern.Expand()",
        ["collapse"] = "ExpandCollapse.Pattern.Collapse()",
        ["select"] = "SelectionItem.Pattern.Select()",
        ["add-to-selection"] = "SelectionItem.Pattern.AddToSelection()",
        ["remove-from-selection"] = "SelectionItem.Pattern.RemoveFromSelection()",
        ["scroll-into-view"] = "ScrollItem.Pattern.ScrollIntoView()",
        ["close"] = "Window.Pattern.Close()",
        ["maximize"] = "Window.Pattern.SetWindowVisualState(WindowVisualState.Maximized)",
        ["minimize"] = "Window.Pattern.SetWindowVisualState(WindowVisualState.Minimized)",
        ["restore"] = "Window.Pattern.SetWindowVisualState(WindowVisualState.Normal)",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<string, string> Scrolls = new Dictionary<string, string>
    {
        ["up"] = "ScrollAmount.NoAmount, ScrollAmount.SmallDecrement",
        ["down"] = "ScrollAmount.NoAmount, ScrollAmount.SmallIncrement",
        ["pageup"] = "ScrollAmount.NoAmount, ScrollAmount.LargeDecrement",
        ["pagedown"] = "ScrollAmount.NoAmount, ScrollAmount.LargeIncrement",
        ["left"] = "ScrollAmount.SmallDecrement, ScrollAmount.NoAmount",
        ["right"] = "ScrollAmount.SmallIncrement, ScrollAmount.NoAmount",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public static string? Call(string action, string? value) => action.ToUpperInvariant() switch
    {
        "SET-VALUE" when value is not null => "Value.Pattern.SetValue(" + FlaUiSelector.Literal(value) + ")",
        "SET-RANGE" => Range(value),
        "SCROLL" => Scrolls.TryGetValue(value ?? "down", out var amounts) ? "Scroll.Pattern.Scroll(" + amounts + ")" : null,
        _ => Calls.GetValueOrDefault(action),
    };

    private static string? Range(string? value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
            ? "RangeValue.Pattern.SetValue(" + number.ToString("R", CultureInfo.InvariantCulture) + ")"
            : null;
}
