using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace WpfAgentInspector.Agent.Inspection;

internal static class BindingOrigin
{
    public static object? Unwrap(object item, Binding binding) => item switch
    {
        DataSourceProvider provider when !binding.BindsDirectlyToSource => provider.Data,
        CollectionViewSource source when !binding.BindsDirectlyToSource => source.View,
        _ => item,
    };

    public static string Label(BindingExpression expression, object item)
    {
        var name = item is Visual or FrameworkContentElement ? Describe.Short(item) : ValueText.TypeName(item.GetType());
        var kind = Bindings.SourceOf(expression.ParentBinding);

        return name + " (" + (kind is "DataContext" ? "DataContext of " + Name(expression.Target) : kind) + ")";
    }

    public static string Missing(BindingExpression expression) => expression.ParentBinding switch
    {
        { ElementName: { Length: > 0 } name } => "no element named '" + name + "' in the name scope of " + Name(expression.Target),
        { RelativeSource: { } relative } => Relative(relative, Name(expression.Target)),
        { Source: not null } => "the binding has not attached to its Source, status " + expression.Status,
        _ => Context(expression),
    };

    private static string Relative(RelativeSource relative, string target) => relative.Mode switch
    {
        RelativeSourceMode.FindAncestor => Texts.Invariant($"no {relative.AncestorType?.Name ?? "ancestor"} at level {relative.AncestorLevel} above {target}"),
        RelativeSourceMode.TemplatedParent => target + " has no templated parent",
        RelativeSourceMode.PreviousData => target + " shows the first item, which has no previous data",
        _ => "RelativeSource " + relative.Mode + " of " + target + " did not resolve",
    };

    private static string Context(BindingExpression expression)
    {
        if (Start(expression) is not { } start)
            return "no DataContext reaches " + Name(expression.Target) + ", status " + expression.Status;

        if (start.GetValue(FrameworkElement.DataContextProperty) is not null)
            return "the binding has not attached to its DataContext, status " + expression.Status;

        return "DataContext is null: " + Setter(start);
    }

    private static DependencyObject? Start(BindingExpression expression)
    {
        var target = expression.Target is FrameworkElement or FrameworkContentElement ? expression.Target : null;

        return target is not null && ReferenceEquals(expression.TargetProperty, FrameworkElement.DataContextProperty) ? TreeChildren.Parent(target) : target;
    }

    private static string Setter(DependencyObject start)
    {
        var top = start;

        for (var current = start; current is not null; current = TreeChildren.Parent(current))
        {
            var source = DependencyPropertyHelper.GetValueSource(current, FrameworkElement.DataContextProperty);

            if (source.BaseValueSource is not (BaseValueSource.Default or BaseValueSource.Inherited))
                return Name(current) + " sets it to null (" + PropertyRows.SourceText(source) + Bindings.Summary(current, FrameworkElement.DataContextProperty).Text + ")";

            top = current;
        }

        return "no ancestor up to " + Name(top) + " sets it";
    }

    private static string Name(DependencyObject? node) => node switch
    {
        null => "a target that is gone",
        Visual or FrameworkContentElement => Describe.Short(node),
        _ => ValueText.TypeName(node.GetType()),
    };
}
