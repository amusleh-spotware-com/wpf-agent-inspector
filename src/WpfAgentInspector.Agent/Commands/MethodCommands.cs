using System.Reflection;
using System.Windows.Input;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class MethodCommands
{
    private static readonly string[] FrameworkPrefixes = ["System", "Presentation", "WindowsBase", "mscorlib", "UIAutomation", "netstandard", "Microsoft.Win32"];

    public static void Register(CommandRouter router)
    {
        router.Add("list_methods", ListAsync);
        router.Add("invoke_method", InvokeAsync);
    }

    private static async Task<CommandResult> ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var element = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var path = arguments.Text("path");
        var all = arguments.Flag("all");
        var filter = arguments.Text("filter");

        return CommandResult.Of(await Ui.OnAsync(element, () => Listing(Target(element, path), all, filter), cancellationToken).ConfigureAwait(false));
    }

    private static object Target(object element, string? path) =>
        path is { Length: > 0 } ? MemberPath.Read(element, path).Value ?? throw AgentErrors.Failed(path + " is null", "pick a path whose value is an object") : element;

    private static string Listing(object target, bool all, string? filter)
    {
        var methods = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => !method.IsSpecialName && method.DeclaringType != typeof(object) && (all || !IsFramework(method.DeclaringType)))
            .Where(method => filter is null || TextScan.ContainsIgnoreCase(method.Name, filter))
            .Select(Signature)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static text => text, StringComparer.Ordinal)
            .ToList();
        var commands = Commands(target).ToList();
        var header = ValueText.TypeName(target.GetType()) + "  " + methods.Count.ToString(CultureInfo.InvariantCulture) + " methods" + (all ? string.Empty : " declared outside the framework (all=true lists every one)");

        return string.Join("\n", new[] { header }.Concat(methods).Concat(commands));
    }

    private static IEnumerable<string> Commands(object target) =>
        target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static property => typeof(ICommand).IsAssignableFrom(property.PropertyType) && property.GetIndexParameters().Length is 0)
            .Select(property => "command " + property.Name + CanExecute(property.GetValue(target) as ICommand));

    private static string CanExecute(ICommand? command) =>
        command is null ? " (null)" : command.CanExecute(null) ? " (can execute)" : " (cannot execute now)";

    private static bool IsFramework(Type? type) =>
        type?.Assembly.GetName().Name is { } name && FrameworkPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));

    private static string Signature(MethodInfo method) =>
        method.Name + "(" + string.Join(", ", method.GetParameters().Select(static parameter => ValueText.TypeName(parameter.ParameterType) + " " + parameter.Name)) + ") : " + ValueText.TypeName(method.ReturnType);

    private static async Task<CommandResult> InvokeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var element = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var path = arguments.Text("path");
        var name = arguments.Required("method");
        var values = arguments.List("args");
        var text = await Ui.OnAsync(element, () => Invoke(Target(element, path), name, values), cancellationToken).ConfigureAwait(false);

        await Ui.SettleAsync((element as System.Windows.Threading.DispatcherObject)?.Dispatcher, cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(text);
    }

    private static string Invoke(object target, string name, IReadOnlyList<string> values)
    {
        if (target.GetType().GetProperty(name) is { } property && typeof(ICommand).IsAssignableFrom(property.PropertyType))
            return Execute(property.GetValue(target) as ICommand, name, values);

        foreach (var method in target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(method => method.Name == name && method.GetParameters().Length == values.Count))
        {
            if (TryConvert(method.GetParameters(), values) is { } converted)
                return "invoked " + ValueText.TypeName(target.GetType()) + "." + name + " -> " + Result(method.ReturnType, method.Invoke(target, converted));
        }

        throw AgentErrors.Failed("no public method " + name + " takes " + values.Count.ToString(CultureInfo.InvariantCulture) + " argument(s) convertible from the values given", "call list_methods to see the signatures, and pass args= one value per parameter");
    }

    private static string Execute(ICommand? command, string name, IReadOnlyList<string> values)
    {
        var parameter = values.Count > 0 ? values[0] : null;

        if (command is null)
            throw AgentErrors.Failed(name + " is null", "the view model has not created the command yet");

        if (!command.CanExecute(parameter))
            throw AgentErrors.Failed(name + ".CanExecute returned false", "change the state that enables it first, then retry");

        command.Execute(parameter);

        return "executed command " + name;
    }

    private static object?[]? TryConvert(ParameterInfo[] parameters, IReadOnlyList<string> values)
    {
        var converted = new object?[parameters.Length];

        try
        {
            for (var index = 0; index < parameters.Length; index++)
                converted[index] = Values.Convert(values[index], parameters[index].ParameterType);

            return converted;
        }
        catch (AgentException)
        {
            return null;
        }
    }

    private static string Result(Type returnType, object? value) =>
        returnType == typeof(void) ? "void" : ValueText.Format(value, 400);
}
