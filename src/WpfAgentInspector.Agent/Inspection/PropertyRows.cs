using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record PropertyRow(string Name, string Value, string Source, bool IsDefault, bool HasBindingError)
{
    public string Render() => Name + " = " + Value + "  " + Source;
}

internal static class PropertyRows
{
    private static readonly Attribute[] AllProperties = [new PropertyFilterAttribute(PropertyFilterOptions.All)];

    public static List<PropertyRow> Collect(object target)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var rows = new List<PropertyRow>();

        foreach (PropertyDescriptor descriptor in TypeDescriptor.GetProperties(target, AllProperties))
        {
            var property = DependencyPropertyDescriptor.FromProperty(descriptor)?.DependencyProperty;
            var name = property is not null && target is DependencyObject owner ? DependencyProperties.DisplayName(property, owner) : descriptor.Name;

            if (seen.Add(name))
                rows.Add(Row(target, name, property, descriptor));
        }

        if (target is DependencyObject dependency)
            AddLocalAttached(dependency, seen, rows);

        rows.Sort(static (left, right) => string.CompareOrdinal(left.Name, right.Name));

        return rows;
    }

    public static PropertyRow Row(object target, string name, DependencyProperty? property, PropertyDescriptor? descriptor)
    {
        var value = Read(target, property, descriptor);

        if (property is null || target is not DependencyObject dependency)
            return new PropertyRow(name, value, "CLR", IsDefault: true, HasBindingError: false);

        var source = DependencyPropertyHelper.GetValueSource(dependency, property);
        var binding = Bindings.Summary(dependency, property);

        return new PropertyRow(name, value, SourceText(source) + binding.Text, source.BaseValueSource is BaseValueSource.Default && binding.Text.Length is 0, binding.IsError);
    }

    public static string SourceText(ValueSource source)
    {
        var builder = new StringBuilder(source.BaseValueSource.ToString(), 48);

        if (source.IsExpression)
            builder.Append(" +Expression");

        if (source.IsAnimated)
            builder.Append(" +Animated");

        if (source.IsCoerced)
            builder.Append(" +Coerced");

        return builder.ToString();
    }

    private static void AddLocalAttached(DependencyObject dependency, HashSet<string> seen, List<PropertyRow> rows)
    {
        var locals = dependency.GetLocalValueEnumerator();

        while (locals.MoveNext())
        {
            var property = locals.Current.Property;
            var name = DependencyProperties.DisplayName(property, dependency);

            if (seen.Add(name))
                rows.Add(Row(dependency, name, property, null));
        }
    }

    private static string Read(object target, DependencyProperty? property, PropertyDescriptor? descriptor)
    {
        try
        {
            var value = property is not null && target is DependencyObject dependency ? dependency.GetValue(property) : descriptor?.GetValue(target);

            return ValueText.Format(value);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return "<" + exception.GetType().Name + ": " + Texts.Clip(exception.Message, 60) + ">";
        }
    }
}

internal readonly record struct BindingSummary(string Text, bool IsError);

internal static class Bindings
{
    public static BindingSummary Summary(DependencyObject target, DependencyProperty property) =>
        BindingOperations.GetBindingExpressionBase(target, property) switch
        {
            BindingExpression single => new BindingSummary(" +Binding(" + (single.ParentBinding.Path?.Path ?? ".") + " " + single.Status + ")", IsError(single)),
            MultiBindingExpression multi => new BindingSummary(" +MultiBinding(" + multi.BindingExpressions.Count.ToString(CultureInfo.InvariantCulture) + " " + multi.Status + ")", multi.HasError),
            PriorityBindingExpression priority => new BindingSummary(" +PriorityBinding(" + priority.Status + ")", priority.HasError),
            _ => new BindingSummary(string.Empty, false),
        };

    public static bool IsError(BindingExpressionBase expression) =>
        expression.Status is BindingStatus.PathError or BindingStatus.UpdateSourceError || expression.HasError;

    public static IEnumerable<string> Details(DependencyObject target, DependencyProperty property) =>
        BindingOperations.GetBindingExpressionBase(target, property) switch
        {
            BindingExpression single => Single(single),
            MultiBindingExpression multi => Multi(multi),
            PriorityBindingExpression priority => ["priority binding: " + priority.BindingExpressions.Count.ToString(CultureInfo.InvariantCulture) + " bindings, status=" + priority.Status],
            _ => [],
        };

    private static IEnumerable<string> Single(BindingExpression expression)
    {
        var binding = expression.ParentBinding;

        yield return Texts.Invariant($"binding: Path={binding.Path?.Path ?? "."} Mode={binding.Mode} UpdateSourceTrigger={binding.UpdateSourceTrigger} Status={expression.Status}");
        yield return "source: " + SourceOf(binding) + " -> " + Resolved(expression);

        if (binding.Converter is { } converter)
            yield return "converter: " + converter.GetType().Name + (binding.ConverterParameter is { } parameter ? " parameter=" + ValueText.Format(parameter) : string.Empty);

        if (binding.StringFormat is { Length: > 0 } format)
            yield return "string format: " + format;

        foreach (var error in (IEnumerable<ValidationError>?)expression.ValidationErrors ?? [])
            yield return "validation error: " + ValueText.Format(error.ErrorContent);
    }

    private static IEnumerable<string> Multi(MultiBindingExpression expression)
    {
        yield return "multibinding: " + expression.BindingExpressions.Count.ToString(CultureInfo.InvariantCulture) + " bindings, converter=" + (expression.ParentMultiBinding.Converter?.GetType().Name ?? "none") + ", status=" + expression.Status;

        foreach (var child in expression.BindingExpressions.OfType<BindingExpression>())
            yield return "  Path=" + (child.ParentBinding.Path?.Path ?? ".") + " Status=" + child.Status + " -> " + Resolved(child);
    }

    private static string SourceOf(Binding binding) => binding switch
    {
        { ElementName.Length: > 0 } => "ElementName=" + binding.ElementName,
        { RelativeSource: { } relative } => "RelativeSource=" + relative.Mode + (relative.AncestorType is { } ancestor ? " " + ancestor.Name : string.Empty),
        { Source: { } source } => "Source=" + ValueText.Format(source),
        _ => "DataContext",
    };

    private static string Resolved(BindingExpression expression) =>
        expression.ResolvedSource is { } source
            ? ValueText.TypeName(source.GetType()) + "." + (expression.ResolvedSourcePropertyName ?? "?")
            : "unresolved (data item " + (expression.DataItem is { } item ? ValueText.TypeName(item.GetType()) : "null") + ")";
}
