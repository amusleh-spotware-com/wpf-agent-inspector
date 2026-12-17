using System.Collections;
using System.Windows;
using System.Windows.Controls;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class StyleCommands
{
    private const int KeyLimit = 60;

    public static void Register(CommandRouter router)
    {
        router.Add("get_resources", ResourcesAsync);
        router.Add("get_styles", StylesAsync);
    }

    private static async Task<CommandResult> ResourcesAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var key = arguments.Text("key");
        var lines = await Ui.OnAsync(target, () => key is null ? Chain(target) : Lookup(target, key), cancellationToken).ConfigureAwait(false);

        if (key is null && Application.Current is { } application)
            lines.AddRange(await Ui.RunAsync(application.Dispatcher, () => Dictionary("Application", application.Resources), cancellationToken).ConfigureAwait(false));

        return CommandResult.Of(lines.Count is 0 ? "0 resources on " + key : string.Join("\n", lines));
    }

    private static List<string> Chain(object target)
    {
        var lines = new List<string>();

        for (var current = target as DependencyObject; current is not null; current = TreeChildren.Parent(current))
        {
            if (Resources(current) is { } dictionary && (dictionary.Count > 0 || dictionary.MergedDictionaries.Count > 0))
                lines.AddRange(Dictionary(Describe.Short(current), dictionary));
        }

        return lines;
    }

    private static ResourceDictionary? Resources(DependencyObject node) => node switch
    {
        FrameworkElement element => element.Resources,
        FrameworkContentElement content => content.Resources,
        _ => null,
    };

    private static List<string> Dictionary(string owner, ResourceDictionary dictionary)
    {
        var lines = new List<string> { owner + " (" + dictionary.Count.ToString(CultureInfo.InvariantCulture) + " keys)" };

        AppendKeys(lines, dictionary, "  ");

        foreach (var merged in dictionary.MergedDictionaries)
        {
            lines.Add("  merged " + (merged.Source?.OriginalString ?? "(inline)") + " (" + merged.Count.ToString(CultureInfo.InvariantCulture) + " keys)");
            AppendKeys(lines, merged, "    ");
        }

        return lines;
    }

    private static void AppendKeys(List<string> lines, ResourceDictionary dictionary, string indent)
    {
        foreach (var key in dictionary.Keys.Cast<object>().Take(KeyLimit))
            lines.Add(indent + KeyText(key) + " = " + Entry(dictionary, key));

        if (dictionary.Count > KeyLimit)
            lines.Add(indent + "+" + (dictionary.Count - KeyLimit).ToString(CultureInfo.InvariantCulture) + " more - pass key= to resolve one");
    }

    private static string Entry(ResourceDictionary dictionary, object key)
    {
        if (!ResourceValues.TryCreated(dictionary, key, out var value))
            return ResourceValues.NotCreated;

        return ValueText.Format(value) + (value is null or string ? string.Empty : "  (" + ValueText.TypeName(value.GetType()) + ")");
    }

    public static string KeyText(object key) => key switch
    {
        Type type => "{x:Type " + type.Name + "}",
        string text => text,
        _ => key.ToString() ?? key.GetType().Name,
    };

    private static List<string> Lookup(object target, string key)
    {
        var element = target as FrameworkElement ?? throw AgentErrors.Unsupported("resources resolve from a FrameworkElement", "pass element= naming a control or window");
        var resolvedKey = ResourceKey(key);
        var value = element.TryFindResource(resolvedKey);

        if (value is null)
            return ["0 resources match key " + key + " from " + Describe.Short(element)];

        return
        [
            "key " + key + " = " + ValueText.Format(value, 200) + "  (" + ValueText.TypeName(value.GetType()) + ")",
            "defined in: " + Owner(element, resolvedKey),
        ];
    }

    public static object ResourceKey(string key)
    {
        var name = key.StartsWith("{x:Type ", StringComparison.Ordinal) && TextScan.EndsWith(key, '}') ? key.Substring(8, key.Length - 9).Trim() : null;

        return name is not null && DependencyProperties.OwnerType(name) is { } type ? type : key;
    }

    private static string Owner(FrameworkElement element, object key)
    {
        for (var current = (DependencyObject?)element; current is not null; current = TreeChildren.Parent(current))
        {
            if (Resources(current) is { } dictionary && dictionary.Contains(key))
                return Describe.Short(current);
        }

        return Application.Current?.Resources.Contains(key) is true ? "Application" : "theme or system resources";
    }

    private static async Task<CommandResult> StylesAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(await Ui.OnAsync(target, () => StyleReport.Of(target), cancellationToken).ConfigureAwait(false));
    }
}

internal static class StyleReport
{
    private const int PartLimit = 30;

    public static string Of(object target)
    {
        if (target is not FrameworkElement element)
            throw AgentErrors.Unsupported(Describe.Short(target) + " is not a FrameworkElement, so it has no style", "pass a control or panel");

        var lines = new List<string> { Describe.Short(element) };

        lines.AddRange(StyleLines(element));
        lines.AddRange(TemplateLines(element));

        return string.Join("\n", lines);
    }

    private static IEnumerable<string> StyleLines(FrameworkElement element)
    {
        var source = DependencyPropertyHelper.GetValueSource(element, FrameworkElement.StyleProperty).BaseValueSource;

        if (element.Style is not { } style)
        {
            yield return "style: none (" + source + ") - the control uses its default theme style";
            yield break;
        }

        yield return "style: key=" + (KeyOf(element, style) ?? "(none)") + " TargetType=" + (style.TargetType?.Name ?? "?") + " source=" + source + BasedOn(style);

        for (var current = style; current is not null; current = current.BasedOn)
        {
            foreach (var setter in current.Setters.OfType<Setter>())
                yield return "  setter " + setter.Property.Name + " = " + ValueText.Format(setter.Value);
        }

        foreach (var line in Triggers(style.Triggers, element, null))
            yield return line;
    }

    private static string BasedOn(Style style) =>
        style.BasedOn is { } parent ? " BasedOn TargetType=" + (parent.TargetType?.Name ?? "?") : string.Empty;

    private static string? KeyOf(FrameworkElement element, Style style)
    {
        for (var current = (DependencyObject?)element; current is not null; current = TreeChildren.Parent(current))
        {
            if (current is FrameworkElement owner && KeyIn(owner.Resources, style) is { } key)
                return key;
        }

        return Application.Current is { } application ? KeyIn(application.Resources, style) : null;
    }

    private static string? KeyIn(ResourceDictionary dictionary, object value) =>
        dictionary.Keys.Cast<object>().FirstOrDefault(key => ReferenceEquals(dictionary[key], value)) is { } key ? StyleCommands.KeyText(key) : null;

    private static IEnumerable<string> TemplateLines(FrameworkElement element)
    {
        if (element is Control { Template: { } template })
        {
            yield return "template: ControlTemplate TargetType=" + (template.TargetType?.Name ?? "?") + " source=" + DependencyPropertyHelper.GetValueSource(element, Control.TemplateProperty).BaseValueSource;

            foreach (var line in Triggers(template.Triggers, element, template))
                yield return line;
        }

        if (element is ContentControl { ContentTemplate: { } contentTemplate })
            yield return "content template: DataTemplate DataType=" + ValueText.Format(contentTemplate.DataType);

        if (element is ItemsControl { ItemTemplate: { } itemTemplate })
            yield return "item template: DataTemplate DataType=" + ValueText.Format(itemTemplate.DataType);

        var parts = Parts(element).Take(PartLimit).ToList();

        if (parts.Count > 0)
            yield return "named parts: " + string.Join(", ", parts);
    }

    private static IEnumerable<string> Parts(FrameworkElement element)
    {
        var pending = new Stack<object>(TreeChildren.VisualChildren(element));

        while (pending.Count > 0)
        {
            var node = pending.Pop();

            if (node is FrameworkElement part && ReferenceEquals(part.TemplatedParent, element))
            {
                if (part.Name.Length > 0)
                    yield return Describe.Short(part);

                foreach (var child in TreeChildren.VisualChildren(part))
                    pending.Push(child);
            }
        }
    }

    private static IEnumerable<string> Triggers(IEnumerable triggers, FrameworkElement element, FrameworkTemplate? template) =>
        triggers.OfType<TriggerBase>().Select(trigger => "  " + TriggerText.Of(trigger, element, template));
}
