using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class BindingProbe : DependencyObject
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register("Value", typeof(object), typeof(BindingProbe));

    public static readonly object Unknown = new();

    public static object? Evaluate(BindingBase bindingBase, FrameworkElement element)
    {
        if (bindingBase is not Binding binding || SourceOf(binding, element) is not { } source)
            return Unknown;

        var probe = new BindingProbe();
        var copy = new Binding { Path = binding.Path, Converter = binding.Converter, ConverterParameter = binding.ConverterParameter, Mode = BindingMode.OneTime, Source = source };

        BindingOperations.SetBinding(probe, ValueProperty, copy);

        var value = probe.GetValue(ValueProperty);

        BindingOperations.ClearBinding(probe, ValueProperty);

        return value;
    }

    private static object? SourceOf(Binding binding, FrameworkElement element) => binding switch
    {
        { ElementName.Length: > 0 } => element.FindName(binding.ElementName),
        { Source: { } source } => source,
        { RelativeSource.Mode: RelativeSourceMode.Self or RelativeSourceMode.TemplatedParent } => element,
        { RelativeSource: { Mode: RelativeSourceMode.FindAncestor, AncestorType: { } type } } => Ancestor(element, type),
        { RelativeSource: not null } => null,
        _ => element.DataContext,
    };

    private static DependencyObject? Ancestor(DependencyObject element, Type type)
    {
        for (var current = VisualTreeHelper.GetParent(element); current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (type.IsInstanceOfType(current))
                return current;
        }

        return null;
    }
}
