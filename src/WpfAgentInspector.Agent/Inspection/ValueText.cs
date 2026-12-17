using System.Collections;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace WpfAgentInspector.Agent.Inspection;

internal static class ValueText
{
    public const int DefaultLimit = 80;

#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif
    private static readonly Dictionary<Type, TypeConverter?> Converters = [];

    public static string Format(object? value, int limit = DefaultLimit) => value switch
    {
        null => "null",
        System.Windows.Threading.DispatcherObject foreign when !foreign.CheckAccess() => "{" + TypeName(foreign.GetType()) + " owned by another UI thread}",
        string text => Texts.Quote(text, limit),
        bool flag => flag ? "True" : "False",
        Enum member => member.ToString(),
        SolidColorBrush brush => brush.Color.ToString(CultureInfo.InvariantCulture),
        Color color => color.ToString(CultureInfo.InvariantCulture),
        Type type => "{x:Type " + type.Name + "}",
        DynamicResourceExtension dynamic => "{DynamicResource " + Format(dynamic.ResourceKey, limit) + "}",
        StaticResourceExtension resource => "{StaticResource " + Format(resource.ResourceKey, limit) + "}",
        System.Windows.Data.Binding binding => "{Binding " + (binding.Path?.Path ?? ".") + "}",
        Visual or FrameworkContentElement => Describe.Short(value),
        double number => number.ToString("0.###", CultureInfo.InvariantCulture),
        float number => number.ToString("0.###", CultureInfo.InvariantCulture),
        IFormattable formattable when value.GetType().IsPrimitive || value is decimal => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => Texts.Clip(Fallback(value), limit),
    };

    public static string TypeName(Type type) =>
        type.IsGenericType ? type.Name.Split('`')[0] + "<" + string.Join(",", type.GetGenericArguments().Select(TypeName)) + ">" : type.Name;

    private static string Fallback(object value)
    {
        if (value is ICollection collection)
            return TypeName(value.GetType()) + " (Count=" + collection.Count.ToString(CultureInfo.InvariantCulture) + ")";

        if (ConverterOf(value.GetType()) is { } converter && Converted(converter, value) is { } converted)
            return converted;

        var text = value.ToString();

        return text is null || text == value.GetType().FullName ? "{" + TypeName(value.GetType()) + "}" : text;
    }

    private static string? Converted(TypeConverter converter, object value)
    {
        try
        {
            return converter.ConvertToInvariantString(value);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    public static TypeConverter? ConverterOf(Type type)
    {
        lock (Gate)
        {
            if (Converters.TryGetValue(type, out var cached))
                return cached;

            var converter = TypeDescriptor.GetConverter(type);
            var useful = converter.GetType() != typeof(TypeConverter) && converter.CanConvertTo(typeof(string)) ? converter : null;

            Converters[type] = useful;

            return useful;
        }
    }
}
