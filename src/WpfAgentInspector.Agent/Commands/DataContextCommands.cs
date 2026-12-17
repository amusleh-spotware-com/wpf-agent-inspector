using System.Reflection;
using System.Windows;
using System.Windows.Input;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class DataContextCommands
{
    private const int PropertyLimit = 80;

    public static void Register(CommandRouter router) => router.Add("get_datacontext", DataContextAsync);

    private static async Task<CommandResult> DataContextAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var filter = arguments.Text("filter");

        return CommandResult.Of(await Ui.OnAsync(target, () => Report(target, filter), cancellationToken).ConfigureAwait(false));
    }

    private static string Report(object target, string? filter)
    {
        if (target is not FrameworkElement element || element.DataContext is not { } context)
            return Describe.Short(target) + " has no DataContext";

        var type = context.GetType();
        var lines = new List<string>
        {
            Describe.Short(target) + " DataContext: " + type.Name + " (" + type.FullName + ") INotifyPropertyChanged=" + (context is System.ComponentModel.INotifyPropertyChanged ? "yes" : "no") + " set on " + Origin(element),
        };

        lines.AddRange(Members(context, type, filter));

        return string.Join("\n", lines);
    }

    private static string Origin(FrameworkElement element)
    {
        DependencyObject current = element;

        while (DependencyPropertyHelper.GetValueSource(current, FrameworkElement.DataContextProperty).BaseValueSource is BaseValueSource.Inherited && TreeChildren.Parent(current) is { } parent)
            current = parent;

        return ReferenceEquals(current, element) ? "this element" : Describe.Short(current) + " (inherited)";
    }

    private static IEnumerable<string> Members(object context, Type type, string? filter)
    {
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => IsReadable(property) && (filter is null || TextScan.ContainsIgnoreCase(property.Name, filter)))
            .OrderBy(static property => property.Name, StringComparer.Ordinal)
            .ToList();

        yield return properties.Count.ToString(CultureInfo.InvariantCulture) + " properties" + (properties.Count > PropertyLimit ? " - showing " + PropertyLimit.ToString(CultureInfo.InvariantCulture) + ", narrow with filter=" : string.Empty);

        foreach (var property in properties.Take(PropertyLimit))
            yield return "  " + property.Name + " : " + ValueText.TypeName(property.PropertyType) + " = " + Value(context, property);
    }

    private static bool IsReadable(PropertyInfo property) => property.CanRead && property.GetIndexParameters().Length is 0;

    private static string Value(object context, PropertyInfo property)
    {
        try
        {
            var value = property.GetValue(context);

            return value is ICommand command ? "CanExecute=" + (command.CanExecute(null) ? "True" : "False") : ValueText.Format(value);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return "<threw " + ((exception as TargetInvocationException)?.InnerException ?? exception).GetType().Name + ">";
        }
    }
}
