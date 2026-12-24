using System.Windows;
using System.Windows.Data;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class SavedValue(DependencyObject owner, DependencyProperty property)
{
    private readonly WeakReference<DependencyObject> reference = new(owner);
    private readonly object local = owner.ReadLocalValue(property);
    private readonly object? current = DependencyPropertyHelper.GetValueSource(owner, property).IsCurrent ? owner.GetValue(property) : null;

    public DependencyObject? Owner => reference.TryGetTarget(out var target) ? target : null;

    public void Override(object value)
    {
        if (Owner is not { } target)
            return;

        if (target.ReadLocalValue(property) is BindingExpressionBase)
            target.ClearValue(property);

        target.SetValue(property, value);
    }

    public bool Restore()
    {
        if (Owner is not { } target)
            return false;

        RestoreLocal(target);

        if (current is not null)
            target.SetCurrentValue(property, current);

        return true;
    }

    public void RestoreUnlessLiteral()
    {
        if (Owner is { } target && (local == DependencyProperty.UnsetValue || local is BindingExpressionBase))
            RestoreLocal(target);
    }

    private void RestoreLocal(DependencyObject target)
    {
        switch (local)
        {
            case var unset when unset == DependencyProperty.UnsetValue:
                target.ClearValue(property);
                break;
            case BindingExpressionBase expression:
                BindingOperations.SetBinding(target, property, expression.ParentBindingBase);
                break;
            default:
                target.SetValue(property, local);
                break;
        }
    }
}
