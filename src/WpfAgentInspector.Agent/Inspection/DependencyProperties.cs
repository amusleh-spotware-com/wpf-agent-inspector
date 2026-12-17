using System.ComponentModel;
using System.Reflection;
using System.Windows;

namespace WpfAgentInspector.Agent.Inspection;

internal static class DependencyProperties
{
    private const BindingFlags StaticFields = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;

#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif
    private static readonly Dictionary<string, Type?> Owners = new(StringComparer.Ordinal);

    public static DependencyProperty? Find(DependencyObject target, string name)
    {
        var dot = name.LastIndexOf('.');

        return dot > 0
            ? Attached(name.Substring(0, dot), name.Substring(dot + 1))
            : Field(target.GetType(), name) ?? DependencyPropertyDescriptor.FromName(name, target.GetType(), target.GetType())?.DependencyProperty;
    }

    public static Type? OwnerType(string name)
    {
        lock (Gate)
        {
            if (Owners.TryGetValue(name, out var cached))
                return cached;

            var found = Scan(name);

            Owners[name] = found;

            return found;
        }
    }

    public static string DisplayName(DependencyProperty property, DependencyObject target) =>
        DependencyPropertyDescriptor.FromProperty(property, target.GetType()) is { IsAttached: false }
            ? property.Name
            : property.OwnerType.Name + "." + property.Name;

    private static DependencyProperty? Attached(string owner, string name) =>
        OwnerType(owner) is { } type ? Field(type, name) : null;

    private static DependencyProperty? Field(Type type, string name) =>
        type.GetField(name + "Property", StaticFields)?.GetValue(null) as DependencyProperty;

    private static Type? Scan(string name)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.IsDynamic)
                continue;

            if (Exported(assembly).FirstOrDefault(type => type.Name == name && IsOwnerShape(type)) is { } match)
                return match;
        }

        return null;
    }

    private static bool IsOwnerShape(Type type) => typeof(DependencyObject).IsAssignableFrom(type) || type is { IsAbstract: true, IsSealed: true };

    private static Type[] Exported(Assembly assembly)
    {
        try
        {
            return assembly.GetExportedTypes();
        }
        catch (Exception exception) when (exception is NotSupportedException or ReflectionTypeLoadException or FileNotFoundException or FileLoadException)
        {
            return [];
        }
    }
}
