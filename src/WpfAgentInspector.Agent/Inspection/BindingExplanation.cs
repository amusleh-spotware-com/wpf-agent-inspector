using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Data;

namespace WpfAgentInspector.Agent.Inspection;

internal static class BindingExplanation
{
    public static IEnumerable<string> Lines(PathValue value)
    {
        if (value is not { Property: { } property, Owner: DependencyObject owner })
            return ["not bound - its value comes from " + ValueText.TypeName(value.Owner.GetType()) + ", not from a dependency property"];

        return BindingOperations.GetBindingExpressionBase(owner, property) is { } expression
            ? ["explain:", .. Walked(expression).Select(static line => "  " + line), "  target: ." + value.Name + " = " + ValueText.Format(value.Value)]
            : ["not bound - its value comes from " + PropertyRows.SourceText(DependencyPropertyHelper.GetValueSource(owner, property))];
    }

    private static IEnumerable<string> Walked(BindingExpressionBase expression) => expression switch
    {
        BindingExpression single => Single(single),
        MultiBindingExpression multi => Group("MultiBinding", multi.BindingExpressions, null).Concat(Shaping(multi.ParentMultiBinding)),
        PriorityBindingExpression priority => Group("PriorityBinding", priority.BindingExpressions, priority.ActiveBindingExpression),
        _ => [expression.GetType().Name + " cannot be walked"],
    };

    private static IEnumerable<string> Group(string title, ReadOnlyCollection<BindingExpressionBase> children, BindingExpressionBase? active)
    {
        yield return Texts.Invariant($"{title}: {children.Count} bindings");

        for (var index = 0; index < children.Count; index++)
        {
            var child = children[index];

            yield return Texts.Invariant($"{index + 1}: {Caption(child)} status={child.Status}{(ReferenceEquals(child, active) ? "  <- active" : string.Empty)}");

            foreach (var line in Walked(child))
                yield return "  " + line;
        }
    }

    private static string Caption(BindingExpressionBase child) =>
        child is BindingExpression single ? "Path=" + (single.ParentBinding.Path?.Path ?? ".") : child.GetType().Name;

    private static IEnumerable<string> Single(BindingExpression expression)
    {
        var binding = expression.ParentBinding;

        if (binding.XPath is { Length: > 0 } query)
            return ["XPath=" + query + " - only Path bindings are walked"];

        if (expression.DataItem is not { } item)
            return ["source: none - " + BindingOrigin.Missing(expression), .. Outcome(binding, new PathWalk([], null, true))];

        var walk = BindingPathWalk.Walk(BindingOrigin.Unwrap(item, binding), binding.Path);

        return ["source: " + BindingOrigin.Label(expression, item), .. walk.Lines, .. Outcome(binding, walk)];
    }

    private static IEnumerable<string> Outcome(Binding binding, PathWalk walk)
    {
        if (walk.Stopped)
            return IsSet(binding.FallbackValue) ? ["FallbackValue used: " + ValueText.Format(binding.FallbackValue)] : [];

        return walk.Value is null && binding.Converter is null && IsSet(binding.TargetNullValue)
            ? ["TargetNullValue used: " + ValueText.Format(binding.TargetNullValue)]
            : Shaping(binding);
    }

    private static IEnumerable<string> Shaping(BindingBase binding)
    {
        var converter = binding switch
        {
            Binding single => single.Converter?.GetType(),
            MultiBinding multi => multi.Converter?.GetType(),
            _ => null,
        };

        if (converter is not null)
            yield return "converter: " + ValueText.TypeName(converter);

        if (binding.StringFormat is { Length: > 0 } format)
            yield return "StringFormat: " + format;
    }

    private static bool IsSet(object? value) => !ReferenceEquals(value, DependencyProperty.UnsetValue);
}
