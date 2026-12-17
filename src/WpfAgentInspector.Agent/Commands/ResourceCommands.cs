using System.Windows;
using System.Windows.Markup;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class ResourceCommands
{
    private const string XamlNamespaces = " xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";

    public static void Register(CommandRouter router) => router.Add("set_resource", SetAsync);

    private static async Task<CommandResult> SetAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var key = StyleCommands.ResourceKey(arguments.Required("key"));
        var value = arguments.Required("value");
        var selector = arguments.Text("element");
        var start = selector is { Length: > 0 } ? await ElementSelector.ResolveAsync(selector, cancellationToken).ConfigureAwait(false) : null;
        var dispatcher = start is DependencyObject node ? node.Dispatcher : Application.Current?.Dispatcher;

        var answer = await Ui.RunAsync(dispatcher, () => Replace(start, key, value), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(answer);
    }

    private static string Replace(object? start, object key, string text)
    {
        var owner = Find(start, key) ?? throw AgentErrors.Failed("no resource dictionary in scope defines '" + StyleCommands.KeyText(key) + "'", "call get_resources element=<element> to list the keys in scope, or pass element= under the window that defines it");
        var previous = owner.Dictionary[key];
        var replacement = Parse(text, previous);

        owner.Dictionary[key] = replacement;

        return "set " + StyleCommands.KeyText(key) + " in " + owner.Name + ": " + ValueText.Format(previous) + " -> " + ValueText.Format(replacement)
            + "\nelements that use it through DynamicResource show it now; StaticResource uses keep the old value until the app reloads them";
    }

    private static ResourceOwner? Find(object? start, object key)
    {
        for (var node = start as DependencyObject; node is not null; node = TreeChildren.Parent(node))
        {
            if (node is FrameworkElement { Resources: { } resources } && Holder(resources, key) is { } holder)
                return new ResourceOwner(Describe.Short(node), holder);
        }

        return Application.Current?.Resources is { } application && Holder(application, key) is { } found ? new ResourceOwner("the application resources", found) : null;
    }

    private static ResourceDictionary? Holder(ResourceDictionary dictionary, object key)
    {
        if (dictionary.Keys.Cast<object>().Contains(key))
            return dictionary;

        return dictionary.MergedDictionaries.Reverse().Select(merged => Holder(merged, key)).FirstOrDefault(static holder => holder is not null);
    }

    private static object Parse(string text, object? previous)
    {
        if (TextScan.StartsWith(text.TrimStart(), '<'))
            return XamlReader.Parse(WithNamespaces(text.Trim()));

        if (previous is not null && ValueText.ConverterOf(previous.GetType()) is { } converter && converter.CanConvertFrom(typeof(string)))
            return converter.ConvertFromInvariantString(text) ?? throw AgentErrors.Failed("'" + text + "' converts to null", "pass a value of the resource's type");

        return previous is null or string ? text : throw AgentErrors.Failed("the resource is a " + previous.GetType().Name + " and has no string converter", "pass the value as XAML, e.g. <SolidColorBrush Color=\"#FF0078D4\"/>");
    }

    private static string WithNamespaces(string xaml)
    {
        if (TextScan.ContainsOrdinal(xaml, "xmlns="))
            return xaml;

        var end = xaml.IndexOfAny([' ', '/', '>'], 1);

        return end < 0 ? xaml : xaml.Insert(end, XamlNamespaces);
    }

    private sealed record ResourceOwner(string Name, ResourceDictionary Dictionary);
}
