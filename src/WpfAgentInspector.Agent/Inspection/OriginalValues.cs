using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;

namespace WpfAgentInspector.Agent.Inspection;

internal static class OriginalValues
{
    private static readonly ConditionalWeakTable<DependencyObject, Dictionary<DependencyProperty, Original>> Store = new();

    public static void Remember(DependencyObject owner, DependencyProperty property)
    {
        var values = Store.GetOrCreateValue(owner);

        if (!values.ContainsKey(property))
            values[property] = Capture(owner, property);
    }

    public static Original Capture(DependencyObject owner, DependencyProperty property) =>
        new(owner.ReadLocalValue(property), owner.GetValue(property));

    public static bool TryRestore(DependencyObject owner, DependencyProperty property)
    {
        if (!Store.TryGetValue(owner, out var values) || !values.TryGetValue(property, out var original))
            return false;

        Restore(owner, property, original);
        values.Remove(property);

        return true;
    }

    public static void Restore(DependencyObject owner, DependencyProperty property, Original original)
    {
        switch (original.Local)
        {
            case var unset when unset == DependencyProperty.UnsetValue:
                owner.ClearValue(property);
                break;
            case BindingExpressionBase expression:
                Rebind(owner, property, expression.ParentBindingBase, original.Effective);
                break;
            default:
                owner.SetValue(property, original.Local);
                break;
        }
    }

    private static void Rebind(DependencyObject owner, DependencyProperty property, BindingBase binding, object effective)
    {
        var restored = BindingOperations.SetBinding(owner, property, binding);

        if (Equals(owner.GetValue(property), effective) || !WritesBack(owner, property, binding))
            return;

        owner.SetCurrentValue(property, effective);
        restored.UpdateSource();
    }

    private static bool WritesBack(DependencyObject owner, DependencyProperty property, BindingBase binding) => binding switch
    {
        Binding { Mode: BindingMode.TwoWay or BindingMode.OneWayToSource } => true,
        Binding { Mode: BindingMode.Default } => property.GetMetadata(owner) is FrameworkPropertyMetadata { BindsTwoWayByDefault: true },
        _ => false,
    };

    internal sealed class Original(object local, object effective)
    {
        public object Local { get; } = local;

        public object Effective { get; } = effective;
    }
}
