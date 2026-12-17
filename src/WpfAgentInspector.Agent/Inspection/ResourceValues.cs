using System.Collections;
using System.Reflection;
using System.Windows;

namespace WpfAgentInspector.Agent.Inspection;

internal static class ResourceValues
{
    public const string NotCreated = "(not created yet)";

    private static readonly FieldInfo? Stored = typeof(ResourceDictionary).GetField("_baseDictionary", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly object? ResourcesField = typeof(FrameworkElement).GetField("ResourcesField", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
    private static readonly MethodInfo? ResourcesGetter = ResourcesField?.GetType().GetMethod("GetValue", [typeof(DependencyObject)]);

    public static IEnumerable<object?> Created(ResourceDictionary dictionary) =>
        Table(dictionary) is { } table ? table.Values.Cast<object?>().Where(static value => !IsDeferred(value)) : [];

    public static bool TryCreated(ResourceDictionary dictionary, object key, out object? value)
    {
        value = null;

        if (Table(dictionary) is not { } table || IsDeferred(table[key]))
            return false;

        value = table[key];

        return true;
    }

    public static ResourceDictionary? Existing(FrameworkElement element) =>
        ResourcesField is not null && ResourcesGetter is not null ? ResourcesGetter.Invoke(ResourcesField, [element]) as ResourceDictionary : null;

    private static Hashtable? Table(ResourceDictionary dictionary) => Stored?.GetValue(dictionary) as Hashtable;

    private static bool IsDeferred(object? value) =>
        value?.GetType().FullName is { } name && DeferredMarkers.Any(marker => TextScan.ContainsOrdinal(name, marker));

    private static readonly string[] DeferredMarkers = ["System.Windows.Baml2006.", "System.Xaml.", "DeferredResourceReference"];
}
