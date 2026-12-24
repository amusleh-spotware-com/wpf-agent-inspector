using System.ComponentModel;
using System.Windows;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed record WatchedValue(string Text, string Source);

internal sealed record ChangeSource(Func<WatchedValue> Read, Action Detach, bool FromModel)
{
    public static ChangeSource Of(object target, string path, Action<bool> changed) => Locate(target, path) switch
    {
        { Property: { } property, Owner: DependencyObject owner } => Dependency(owner, property, changed),
        { Descriptor: { } descriptor, Owner: INotifyPropertyChanged model } => Model(model, descriptor, changed),
        _ => throw AgentErrors.Unsupported(path + " of " + Describe.Short(target) + " announces no changes", "watch a dependency property, or a property of a class that implements INotifyPropertyChanged; wait_for waits for any other value"),
    };

    private static ChangeSource Dependency(DependencyObject owner, DependencyProperty property, Action<bool> changed)
    {
        var descriptor = DependencyPropertyDescriptor.FromProperty(property, owner.GetType());

        descriptor.AddValueChanged(owner, OnChanged);

        return new ChangeSource(Read, Detach, FromModel: false);

        void OnChanged(object? sender, EventArgs arguments) => changed(true);
        void Detach() => descriptor.RemoveValueChanged(owner, OnChanged);
        WatchedValue Read() => new(ValueText.Format(owner.GetValue(property)), PropertyRows.SourceText(DependencyPropertyHelper.GetValueSource(owner, property)));
    }

    private static ChangeSource Model(INotifyPropertyChanged model, PropertyDescriptor descriptor, Action<bool> changed)
    {
        var held = new WeakReference<INotifyPropertyChanged>(model);

        model.PropertyChanged += OnChanged;

        return new ChangeSource(Read, Detach, FromModel: true);

        void OnChanged(object? sender, PropertyChangedEventArgs arguments)
        {
            if (string.IsNullOrEmpty(arguments.PropertyName) || arguments.PropertyName == descriptor.Name)
                changed(!string.IsNullOrEmpty(arguments.PropertyName));
        }

        void Detach()
        {
            if (held.TryGetTarget(out var live))
                live.PropertyChanged -= OnChanged;
        }

        WatchedValue Read() => new(held.TryGetTarget(out var live) ? ValueText.Format(descriptor.GetValue(live)) : "gone", "CLR");
    }

    private static PathValue Locate(object target, string path)
    {
        try
        {
            return MemberPath.Read(target, path);
        }
        catch (AgentException exception) when (exception.Code is "PropertyNotFound" && ContextOf(target) is not null)
        {
            return InContext(target, ContextOf(target)!, path);
        }
    }

    private static PathValue InContext(object target, object context, string path)
    {
        try
        {
            return MemberPath.Read(context, path);
        }
        catch (AgentException exception) when (exception.Code is "PropertyNotFound")
        {
            throw AgentErrors.PropertyNotFound(Describe.Short(target) + " with DataContext " + ValueText.TypeName(context.GetType()), path);
        }
    }

    private static object? ContextOf(object target) => target switch
    {
        FrameworkElement element => element.DataContext,
        FrameworkContentElement content => content.DataContext,
        _ => null,
    };
}
