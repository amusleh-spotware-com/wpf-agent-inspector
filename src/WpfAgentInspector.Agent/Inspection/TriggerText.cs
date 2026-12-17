using System.Windows;
using System.Windows.Data;

namespace WpfAgentInspector.Agent.Inspection;

internal static class TriggerText
{
    public static string Of(TriggerBase trigger, FrameworkElement element, FrameworkTemplate? template) => trigger switch
    {
        Trigger single => "trigger " + Condition(single.SourceName, single.Property, single.Value) + State(PropertyActive(element, template, single.SourceName, single.Property, single.Value)) + Setters(single.Setters),
        MultiTrigger multi => "multi-trigger " + string.Join(" and ", multi.Conditions.Select(static condition => Condition(condition.SourceName, condition.Property, condition.Value))) + State(multi.Conditions.All(condition => PropertyActive(element, template, condition.SourceName, condition.Property, condition.Value))) + Setters(multi.Setters),
        DataTrigger data => "data-trigger " + BindingText(data.Binding) + "=" + ValueText.Format(data.Value) + State(DataActive(element, data.Binding, data.Value)) + Setters(data.Setters),
        MultiDataTrigger multiData => "multi-data-trigger " + string.Join(" and ", multiData.Conditions.Select(static condition => BindingText(condition.Binding) + "=" + ValueText.Format(condition.Value))) + State(multiData.Conditions.All(condition => DataActive(element, condition.Binding, condition.Value) is true) ? true : null) + Setters(multiData.Setters),
        EventTrigger events => "event-trigger " + (events.RoutedEvent?.Name ?? "?") + " actions=" + events.Actions.Count.ToString(CultureInfo.InvariantCulture),
        _ => trigger.GetType().Name,
    };

    private static string Condition(string? sourceName, DependencyProperty? property, object? value) =>
        (sourceName is { Length: > 0 } ? sourceName + "." : string.Empty) + (property?.Name ?? "?") + "=" + ValueText.Format(value);

    private static string BindingText(BindingBase? binding) => binding switch
    {
        Binding single => "{Binding " + (single.Path?.Path ?? ".") + "}",
        null => "{Binding ?}",
        _ => "{" + binding.GetType().Name + "}",
    };

    private static string State(bool? active) => active switch
    {
        true => "  ACTIVE",
        false => "  inactive",
        null => "  unknown",
    };

    private static string Setters(SetterBaseCollection setters) =>
        setters.Count is 0 ? string.Empty : " -> " + string.Join("; ", setters.OfType<Setter>().Select(static setter => setter.Property.Name + "=" + ValueText.Format(setter.Value)));

    private static bool PropertyActive(FrameworkElement element, FrameworkTemplate? template, string? sourceName, DependencyProperty? property, object? expected)
    {
        var target = sourceName is { Length: > 0 } && template is not null ? template.FindName(sourceName, element) as DependencyObject : element;

        return target is not null && property is not null && Matches(target.GetValue(property), expected);
    }

    private static bool? DataActive(FrameworkElement element, BindingBase? binding, object? expected)
    {
        if (binding is null)
            return null;

        var actual = BindingProbe.Evaluate(binding, element);

        return ReferenceEquals(actual, BindingProbe.Unknown) ? null : Matches(actual, expected);
    }

    private static bool Matches(object? actual, object? expected) =>
        Equals(actual, expected) || (actual is not null && expected is not null && string.Equals(Values.Plain(actual), Values.Plain(expected), StringComparison.OrdinalIgnoreCase));
}
