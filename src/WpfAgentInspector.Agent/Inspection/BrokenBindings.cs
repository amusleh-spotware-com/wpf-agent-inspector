using System.Windows;
using System.Windows.Data;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record BrokenBinding(string Line, List<BindingTarget> Targets);

internal sealed record BindingTarget(string Path, string Element, string Property)
{
    public bool Repeats(string trace) =>
        TextScan.ContainsOrdinal(trace, "path error:")
        && TextScan.ContainsOrdinal(trace, "BindingExpression:Path=" + Path + ";")
        && TextScan.ContainsOrdinal(trace, "target element is '" + Element + "'")
        && TextScan.ContainsOrdinal(trace, "target property is '" + Property + "'");
}

internal static class BrokenBindings
{
    public static List<BrokenBinding> Under(object root)
    {
        var broken = new List<BrokenBinding>();
        var pending = new Stack<object>();

        pending.Push(root);

        while (pending.Count > 0)
        {
            var node = pending.Pop();

            if (node is DependencyObject dependency)
                broken.AddRange(Broken(dependency));

            ElementSelector.PushChildren(pending, node);
        }

        return broken;
    }

    private static IEnumerable<BrokenBinding> Broken(DependencyObject node)
    {
        var locals = node.GetLocalValueEnumerator();

        while (locals.MoveNext())
        {
            if (locals.Current.Value is BindingExpressionBase expression && Bindings.IsError(expression))
                yield return new BrokenBinding(Line(node, locals.Current.Property), Targets(node, locals.Current.Property, expression));
        }
    }

    private static string Line(DependencyObject node, DependencyProperty property) =>
        Describe.Short(node) + " ." + DependencyProperties.DisplayName(property, node) + "  " + Bindings.Summary(node, property).Text.TrimStart() + Validation(node);

    private static List<BindingTarget> Targets(DependencyObject node, DependencyProperty property, BindingExpressionBase expression) =>
        [.. Leaves(expression)
            .Where(static leaf => leaf.Status is BindingStatus.PathError)
            .Select(leaf => new BindingTarget(leaf.ParentBinding.Path?.Path ?? string.Empty, node.GetType().Name, property.Name))];

    private static IEnumerable<BindingExpression> Leaves(BindingExpressionBase expression) => expression switch
    {
        BindingExpression single => [single],
        MultiBindingExpression multi => multi.BindingExpressions.SelectMany(Leaves),
        PriorityBindingExpression priority => priority.BindingExpressions.SelectMany(Leaves),
        _ => [],
    };

    private static string Validation(DependencyObject node) =>
        System.Windows.Controls.Validation.GetHasError(node)
            ? "  validation: " + string.Join("; ", System.Windows.Controls.Validation.GetErrors(node).Select(static error => ValueText.Format(error.ErrorContent)))
            : string.Empty;
}
