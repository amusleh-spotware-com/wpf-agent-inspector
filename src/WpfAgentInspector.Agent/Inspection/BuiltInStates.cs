using System.Reflection;
using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class BuiltInStates
{
    public const string Disabled = "disabled";

    private const BindingFlags KeyFields = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;

    public static IReadOnlyList<string> Names { get; } = ["hover", "pressed", "focused", Disabled];

    public static string? Find(string name, StringComparison comparison) =>
        Names.FirstOrDefault(state => string.Equals(state, name, comparison));

    public static string? TestedBy(DependencyProperty? property) =>
        property is null ? null : Names.FirstOrDefault(state => Properties(state).Any(name => name == property.Name));

    public static bool IsOn(FrameworkElement element, string state) =>
        Properties(state).All(name => DependencyProperties.Find(element, name) is { } property && element.GetValue(property) is bool value && value == (state is not Disabled));

    public static List<DependencyPropertyKey> Keys(FrameworkElement element, string state) =>
        [.. Properties(state).Select(name => Key(element, name))];

    private static string[] Properties(string state) => state switch
    {
        "hover" => ["IsMouseOver"],
        "pressed" => ["IsPressed"],
        "focused" => ["IsFocused", "IsKeyboardFocusWithin", "IsKeyboardFocused"],
        _ => ["IsEnabled"],
    };

    private static DependencyPropertyKey Key(FrameworkElement element, string name)
    {
        var property = DependencyProperties.Find(element, name) ?? throw AgentErrors.Unsupported(Describe.Short(element) + " has no " + name + " property", "pass a control that has it, such as a Button, or call force_state without state= to list what this element supports");

        return KeyOf(property) ?? throw AgentErrors.Unsupported("this WPF version keeps no DependencyPropertyKey for " + property.OwnerType.Name + "." + name + ", so it cannot be forced", "force a visual state instead - force_state without state= lists them - or hover the element with send_input mode=os");
    }

    private static DependencyPropertyKey? KeyOf(DependencyProperty property) =>
        property.OwnerType.GetFields(KeyFields)
            .Where(static field => field.FieldType == typeof(DependencyPropertyKey))
            .Select(static field => field.GetValue(null) as DependencyPropertyKey)
            .FirstOrDefault(key => key?.DependencyProperty == property);
}
