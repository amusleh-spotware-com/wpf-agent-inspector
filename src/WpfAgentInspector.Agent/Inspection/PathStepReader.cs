using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Data;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class PathStepReader(PropertyPath? path)
{
    public PathValue? Read(object owner, PathStep step) => step.Kind switch
    {
        PathStepKind.Index => MemberPath.Indexed(Plain(owner, string.Empty, owner), Key(step.Text)),
        PathStepKind.CurrentItem => Plain(owner, "/", CurrentItem(owner)),
        PathStepKind.Qualified => Qualified(owner, step.Text),
        _ => Member(owner, step.Text),
    };

    public string Label(PathStep step) => step.Kind switch
    {
        PathStepKind.Index => "[" + Key(step.Text) + "]",
        PathStepKind.CurrentItem => "/ (current item)",
        PathStepKind.Qualified => ".(" + Name(step) + ")",
        _ => "." + step.Text,
    };

    public string Name(PathStep step) => step.Kind is not PathStepKind.Qualified ? step.Text : Parameter(step.Text) switch
    {
        DependencyProperty property => property.OwnerType.Name + "." + property.Name,
        PropertyInfo property => property.DeclaringType?.Name + "." + property.Name,
        PropertyDescriptor property => property.ComponentType.Name + "." + property.Name,
        _ => step.Text,
    };

    private PathValue? Qualified(object owner, string name) => Parameter(name) switch
    {
        DependencyProperty property => Dependency(owner, property),
        PropertyInfo property => new PathValue(owner, property.Name, property.GetValue(owner), property.PropertyType, null, null),
        PropertyDescriptor property => new PathValue(owner, property.Name, property.GetValue(owner), property.PropertyType, null, property),
        _ => Named(owner, name.Substring(name.IndexOf(':') + 1)),
    };

    private static PathValue? Named(object owner, string name) =>
        owner is DependencyObject target && DependencyProperties.Find(target, name) is { } property
            ? Dependency(owner, property)
            : Member(owner, name.Substring(name.LastIndexOf('.') + 1));

    private static PathValue? Dependency(object owner, DependencyProperty property) =>
        owner is DependencyObject target ? new PathValue(owner, property.Name, target.GetValue(property), property.PropertyType, property, null) : null;

    private static PathValue? Member(object owner, string name)
    {
        if (IsProperty(owner, name))
            return MemberPath.Property(owner, name);

        return owner is IEnumerable and not string && CurrentItem(owner) is { } item && IsProperty(item, name) ? MemberPath.Property(item, name) : null;
    }

    private static bool IsProperty(object owner, string name) =>
        (owner is DependencyObject target && DependencyProperties.Find(target, name) is not null) || TypeDescriptor.GetProperties(owner)[name] is not null;

    private static object? CurrentItem(object owner) =>
        (owner as ICollectionView ?? CollectionViewSource.GetDefaultView(owner))?.CurrentItem;

    private static PathValue Plain(object owner, string name, object? value) => new(owner, name, value, value?.GetType() ?? typeof(object), null, null);

    private string Key(string index)
    {
        var close = index.IndexOf(')');

        if (!TextScan.StartsWith(index, '(') || close < 0)
            return index;

        return close == index.Length - 1 && Parameter(index.Substring(1, close - 1)) is { } value
            ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
            : index.Substring(close + 1);
    }

    private object? Parameter(string text) =>
        path is not null && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < path.PathParameters.Count ? path.PathParameters[index] : null;
}
