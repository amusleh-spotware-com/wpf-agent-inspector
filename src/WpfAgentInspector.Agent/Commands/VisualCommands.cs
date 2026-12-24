using System.Windows.Controls;
using System.Windows.Markup;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class VisualCommands
{
    public static void Register(CommandRouter router)
    {
        router.Add("screenshot", ScreenshotAsync);
        router.Add("highlight", HighlightAsync);
        router.Add("get_layout", LayoutAsync);
        router.Add("get_xaml", XamlAsync);
    }

    private static async Task<CommandResult> ScreenshotAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);

        if (arguments.Text("compare") is { Length: > 0 } baseline)
            return await ScreenshotComparison.RunAsync(target, baseline, cancellationToken).ConfigureAwait(false);

        var maxSize = arguments.Integer("maxSize", 1600, 16, Capture.LongestSide);
        var snapshot = await Ui.OnAsync(target, () => Capture.Png(target, maxSize), cancellationToken).ConfigureAwait(false);

        return new CommandResult(snapshot.Text, snapshot.Png);
    }

    private static async Task<CommandResult> HighlightAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveAsync(arguments.Required("element"), cancellationToken).ConfigureAwait(false);
        var seconds = TimeSpan.FromSeconds(arguments.Integer("seconds", 3, 1, 60));

        return CommandResult.Of(await Ui.OnAsync(target, () => HighlightAdorner.Show(target, seconds), cancellationToken).ConfigureAwait(false));
    }

    private static async Task<CommandResult> LayoutAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(await Ui.OnAsync(target, () => LayoutReport.Of(target), cancellationToken).ConfigureAwait(false));
    }

    private static async Task<CommandResult> XamlAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var template = arguments.Flag("template");
        var limit = arguments.Integer("maxChars", 8000, 200, 200000);

        return CommandResult.Of(await Ui.OnAsync(target, () => WithSource(Serialized(target, template, limit), XamlSource.Line(target)), cancellationToken).ConfigureAwait(false));
    }

    private static string Serialized(object target, bool template, int limit)
    {
        var subject = template
            ? (target as Control)?.Template ?? throw AgentErrors.Unsupported(Describe.Short(target) + " has no control template", "drop template=true, or pass a Control")
            : target;
        var xaml = Save(subject);
        var header = Describe.Short(target) + (template ? " template" : string.Empty) + "  " + xaml.Length.ToString(CultureInfo.InvariantCulture) + " chars";

        return xaml.Length <= limit
            ? header + "\n" + xaml
            : header + " truncated at maxChars=" + limit.ToString(CultureInfo.InvariantCulture) + "\n" + xaml.Substring(0, limit);
    }

    private static string Save(object subject)
    {
        try
        {
            return XamlWriter.Save(subject);
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException or ArgumentException or System.Security.SecurityException)
        {
            throw AgentErrors.Failed("XamlWriter could not serialize " + subject.GetType().Name + ": " + exception.Message, "serialize a smaller element, or read it with get_properties");
        }
    }

    private static string WithSource(string serialized, string source)
    {
        var firstLine = serialized.IndexOf('\n');

        return serialized.StartsWith("ERROR", StringComparison.Ordinal) ? serialized
            : firstLine < 0 ? serialized + "\n" + source
            : serialized.Insert(firstLine + 1, source + "\n");
    }
}
