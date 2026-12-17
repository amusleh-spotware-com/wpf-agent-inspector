using System.ComponentModel;
using System.Reflection;
using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record PathValue(object Owner, string Name, object? Value, Type Type, DependencyProperty? Property, PropertyDescriptor? Descriptor);

internal static class MemberPath
{
    public static PathValue Read(object target, string path)
    {
        var segments = Split(path);
        var current = First(target, segments[0]);

        for (var index = 1; index < segments.Count; index++)
            current = Member(current, segments[index]);

        return current;
    }

    public static PathValue First(object target, string name)
    {
        var (head, indexes) = Indexes(name);
        var value = Property(target, head);

        foreach (var index in indexes)
            value = Indexed(value, index);

        return value;
    }

    public static PathValue Property(object target, string name)
    {
        if (target is DependencyObject dependency && DependencyProperties.Find(dependency, name) is { } property)
            return new PathValue(target, name, dependency.GetValue(property), property.PropertyType, property, null);

        if (TypeDescriptor.GetProperties(target)[name] is { } descriptor)
            return new PathValue(target, name, descriptor.GetValue(target), descriptor.PropertyType, null, descriptor);

        if (target.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance) is { } field)
            return new PathValue(target, name, field.GetValue(target), field.FieldType, null, null);

        throw AgentErrors.PropertyNotFound(Owner(target), name);
    }

    private static PathValue Member(PathValue parent, string segment)
    {
        var (head, indexes) = Indexes(segment);
        var owner = parent.Value ?? throw Null(parent);
        var value = head.Length is 0 ? parent : Property(owner, head);

        foreach (var index in indexes)
            value = Indexed(value, index);

        return value;
    }

    private static PathValue Indexed(PathValue parent, string index)
    {
        var owner = parent.Value ?? throw Null(parent);

        if (owner is System.Collections.IList list && int.TryParse(index, NumberStyles.Integer, CultureInfo.InvariantCulture, out var position))
        {
            return position >= 0 && position < list.Count
                ? Entry(parent, index, list[position])
                : throw AgentErrors.Invalid("path", index, "an index below " + list.Count.ToString(CultureInfo.InvariantCulture));
        }

        var indexer = owner.GetType().GetProperties().FirstOrDefault(static property => property.GetIndexParameters().Length is 1)
            ?? throw AgentErrors.PropertyNotFound(Owner(owner), "[" + index + "]");
        var key = Values.Convert(index, indexer.GetIndexParameters()[0].ParameterType);

        return Entry(parent, index, indexer.GetValue(owner, [key]));
    }

    private static PathValue Entry(PathValue parent, string index, object? value) =>
        new(parent.Value!, parent.Name + "[" + index + "]", value, value?.GetType() ?? typeof(object), null, null);

    private static List<string> Split(string path)
    {
        var trimmed = path.Trim();

        if (trimmed.Length > 2 && trimmed[0] == '(' && trimmed.IndexOf(')') is var close and > 0)
            return [trimmed.Substring(1, close - 1), .. Rest(trimmed.Substring(close + 1))];

        var attached = AttachedPrefix(trimmed);

        return attached is null ? [.. trimmed.Split('.')] : [attached, .. Rest(trimmed.Substring(attached.Length))];
    }

    private static string? AttachedPrefix(string path)
    {
        var parts = path.Split('.');

        return parts.Length >= 2 && parts[0].Length > 0 && char.IsUpper(parts[0][0]) && DependencyProperties.OwnerType(parts[0]) is not null
            ? parts[0] + "." + parts[1]
            : null;
    }

    private static string[] Rest(string text) =>
        text.TrimStart('.').Split(['.'], StringSplitOptions.RemoveEmptyEntries);

    private static IndexedSegment Indexes(string segment)
    {
        var open = segment.IndexOf('[');

        if (open < 0)
            return new IndexedSegment(segment, []);

        var indexes = segment.Substring(open).Split(['[', ']'], StringSplitOptions.RemoveEmptyEntries).ToList();

        return new IndexedSegment(segment.Substring(0, open), indexes);
    }

    private readonly record struct IndexedSegment(string Head, List<string> Indexes);

    private static string Owner(object target) => target is DependencyObject ? Describe.Short(target) : ValueText.TypeName(target.GetType());

    private static AgentException Null(PathValue value) =>
        AgentErrors.Failed(value.Name + " is null, so the path cannot continue past it", "shorten the path to '" + value.Name + "'");
}
