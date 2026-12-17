using System.ComponentModel;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class Values
{
    public static object? Convert(string text, Type type)
    {
        if (text is "null" or "{x:Null}")
            return type.IsValueType && Nullable.GetUnderlyingType(type) is null ? throw AgentErrors.Invalid("value", text, "a " + type.Name + " (it cannot be null)") : null;

        if (Handles.TryParse(text, out var id) && !type.IsPrimitive && type != typeof(string))
            return Handles.Find(id) ?? throw AgentErrors.ElementGone(text);

        if (type == typeof(string) || type == typeof(object))
            return text;

        return FromConverter(text, Nullable.GetUnderlyingType(type) ?? type);
    }

    public static bool Same(object? actual, string expected)
    {
        if (actual is null)
            return expected is "null" or "{x:Null}";

        return string.Equals(Plain(actual), expected, StringComparison.OrdinalIgnoreCase)
            || string.Equals(ValueText.Format(actual, int.MaxValue), expected, StringComparison.OrdinalIgnoreCase);
    }

    public static string Plain(object? value) => value switch
    {
        null => "null",
        string text => text,
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    private static object? FromConverter(string text, Type type)
    {
        var converter = TypeDescriptor.GetConverter(type);

        try
        {
            return converter.CanConvertFrom(typeof(string))
                ? converter.ConvertFromInvariantString(text)
                : System.Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
        }
        catch (Exception exception) when (exception is FormatException or NotSupportedException or InvalidCastException or ArgumentException or OverflowException)
        {
            throw AgentErrors.Invalid("value", text, "a " + type.Name + " (" + exception.Message + ")");
        }
    }
}
