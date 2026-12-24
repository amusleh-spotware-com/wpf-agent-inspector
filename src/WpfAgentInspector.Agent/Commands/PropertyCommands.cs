using System.Windows;
using System.Windows.Data;
using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class PropertyCommands
{
    private const int DelveLimit = 40;

    public static void Register(CommandRouter router)
    {
        router.Add("get_properties", PropertiesAsync);
        router.Add("get_property", PropertyAsync);
        router.Add("set_property", SetAsync);
        router.Add("binding_errors", BindingErrorsAsync);
    }

    private static async Task<CommandResult> PropertiesAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var all = arguments.Flag("all");
        var filter = arguments.Text("filter");

        return CommandResult.Of(await Ui.OnAsync(target, () => Properties(target, all, filter), cancellationToken).ConfigureAwait(false));
    }

    private static string Properties(object target, bool all, string? filter)
    {
        var rows = PropertyRows.Collect(target);
        var names = new NameFilter(filter);
        var shown = rows.Where(row => (all || !row.IsDefault) && names.Matches(row.Name)).ToList();
        var scope = all ? "properties" : "set properties (all=true adds the defaults)";
        var header = Describe.Short(target) + "  " + shown.Count.ToString(CultureInfo.InvariantCulture) + " of " + rows.Count.ToString(CultureInfo.InvariantCulture) + " " + scope;

        return header + "\n" + string.Join("\n", shown.Select(static row => row.Render()));
    }

    private static async Task<CommandResult> PropertyAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var path = arguments.Required("name");

        return CommandResult.Of(await Ui.OnAsync(target, () => Detail(target, path), cancellationToken).ConfigureAwait(false));
    }

    private static string Detail(object target, string path)
    {
        var value = MemberPath.Read(target, path);
        var lines = new List<string>
        {
            Describe.Short(target) + " ." + path + " : " + ValueText.TypeName(value.Type),
            "value: " + ValueText.Format(value.Value, 400),
        };

        if (value is { Property: { } property, Owner: DependencyObject owner })
            lines.AddRange(DependencyDetail(owner, property));

        lines.AddRange(Delve(value.Value));

        return string.Join("\n", lines);
    }

    private static IEnumerable<string> DependencyDetail(DependencyObject owner, DependencyProperty property)
    {
        yield return "source: " + PropertyRows.SourceText(DependencyPropertyHelper.GetValueSource(owner, property));
        yield return "default: " + ValueText.Format(property.GetMetadata(owner.GetType()).DefaultValue);

        foreach (var line in Bindings.Details(owner, property))
            yield return line;
    }

    private static IEnumerable<string> Delve(object? value)
    {
        if (value is null or string || value.GetType().IsPrimitive || value is Enum or decimal || IsElement(value))
            yield break;

        var rows = PropertyRows.Collect(value).Where(static row => row.Source is "CLR" || !row.IsDefault).Take(DelveLimit).ToList();

        if (rows.Count is 0)
            yield break;

        yield return "members:";

        foreach (var row in rows)
            yield return "  " + row.Name + " = " + row.Value;
    }

    private static bool IsElement(object value) => value is System.Windows.Media.Visual or FrameworkContentElement;

    private static async Task<CommandResult> SetAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var name = arguments.Required("name");
        var clear = arguments.Flag("clear");

        if (arguments.Flag("revert"))
            return CommandResult.Of(await Ui.OnAsync(target, () => Revert(target, name), cancellationToken).ConfigureAwait(false));

        var value = clear ? null : arguments.Text("value") ?? throw AgentErrors.Missing("value");

        return CommandResult.Of(await Ui.OnAsync(target, () => Assign(target, name, value), cancellationToken).ConfigureAwait(false));
    }

    private static string Assign(object target, string name, string? value)
    {
        var path = MemberPath.Read(target, name);

        if (path is { Property: { } property, Owner: DependencyObject owner })
        {
            OriginalValues.Remember(owner, property);
            AssignDependency(owner, property, value);
        }
        else
        {
            AssignClr(path, value);
        }

        var fresh = MemberPath.Read(target, name);
        var row = fresh is { Property: { } freshProperty, Owner: DependencyObject freshOwner }
            ? PropertyRows.Row(freshOwner, fresh.Name, freshProperty, null)
            : new PropertyRow(fresh.Name, ValueText.Format(fresh.Value), "CLR", false, false);

        return (value is null ? "cleared " : "set ") + Describe.Short(target) + " " + row.Render();
    }

    private static void AssignDependency(DependencyObject owner, DependencyProperty property, string? value)
    {
        if (property.ReadOnly)
            throw AgentErrors.Unsupported(property.Name + " is read-only", "set a writable property; get_properties all=true lists them");

        switch (value)
        {
            case null:
                owner.ClearValue(property);
                break;
            case var binding when Markup(binding, "Binding") is { } bindingPath:
                BindingOperations.SetBinding(owner, property, new Binding(bindingPath));
                break;
            case var dynamic when Markup(dynamic, "DynamicResource") is { } key && owner is FrameworkElement element:
                element.SetResourceReference(property, key);
                break;
            case var resource when Markup(resource, "StaticResource") is { } key && owner is FrameworkElement element:
                owner.SetValue(property, element.FindResource(key));
                break;
            default:
                owner.SetValue(property, Values.Convert(value, property.PropertyType));
                break;
        }
    }

    private static void AssignClr(PathValue path, string? value)
    {
        if (path.Descriptor is not { IsReadOnly: false } descriptor)
            throw AgentErrors.Unsupported(path.Name + " cannot be set", "set a writable property, or call a method with invoke_method");

        descriptor.SetValue(path.Owner, value is null ? null : Values.Convert(value, descriptor.PropertyType));
    }

    private static string? Markup(string text, string extension)
    {
        var prefix = "{" + extension;

        if (!text.StartsWith(prefix, StringComparison.Ordinal) || !TextScan.EndsWith(text, '}'))
            return null;

        var inner = text.Substring(prefix.Length, text.Length - prefix.Length - 1).Trim();

        return inner.StartsWith("Path=", StringComparison.Ordinal) ? inner.Substring(5) : inner;
    }

    private static async Task<CommandResult> BindingErrorsAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var lines = new List<string>();

        foreach (var root in await UiRoots.AllAsync(includeHidden: true, cancellationToken).ConfigureAwait(false))
            lines.AddRange(await Ui.RunAsync(root.Dispatcher, () => BrokenBindings(root.Visual), cancellationToken).ConfigureAwait(false));

        var traced = TraceLog.Unique("System.Windows.Data Error", 50);
        var header = lines.Count.ToString(CultureInfo.InvariantCulture) + " broken bindings in the live tree, " + traced.Count.ToString(CultureInfo.InvariantCulture) + " binding errors traced since the agent started";

        return CommandResult.Of(string.Join("\n", new[] { header }.Concat(lines).Concat(traced)));
    }

    private static List<string> BrokenBindings(object root)
    {
        var broken = new List<string>();
        var pending = new Stack<object>();

        pending.Push(root);

        while (pending.Count > 0)
        {
            var node = pending.Pop();

            if (node is DependencyObject dependency)
                broken.AddRange(Broken(dependency));

            ElementSelector.PushChildren(pending, node);
        }

        return broken;
    }

    private static IEnumerable<string> Broken(DependencyObject node)
    {
        var locals = node.GetLocalValueEnumerator();

        while (locals.MoveNext())
        {
            if (locals.Current.Value is BindingExpressionBase expression && Bindings.IsError(expression))
                yield return Describe.Short(node) + " ." + DependencyProperties.DisplayName(locals.Current.Property, node) + "  " + Bindings.Summary(node, locals.Current.Property).Text.TrimStart() + Validation(node);
        }
    }

    private static string Validation(DependencyObject node) =>
        System.Windows.Controls.Validation.GetHasError(node)
            ? "  validation: " + string.Join("; ", System.Windows.Controls.Validation.GetErrors(node).Select(static error => ValueText.Format(error.ErrorContent)))
            : string.Empty;

    private static string Revert(object target, string name)
    {
        var path = MemberPath.Read(target, name);

        if (path is not { Property: { } property, Owner: DependencyObject owner } || !OriginalValues.TryRestore(owner, property))
            throw AgentErrors.Failed("nothing to revert: ." + name + " of " + Describe.Short(target) + " was not changed with set_property since the agent started", "revert only undoes set_property edits; set the value you want instead");

        return "reverted " + Describe.Short(target) + " " + PropertyRows.Row(owner, path.Name, property, null).Render();
    }
}
