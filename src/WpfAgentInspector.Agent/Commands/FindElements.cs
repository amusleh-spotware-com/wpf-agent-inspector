using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class FindElements
{
    public static async Task<CommandResult> AnswerAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var filter = ElementFilter.From(arguments);
        var limit = arguments.Integer("max", 50, 1, 2000);
        var scope = await SearchScope.OfAsync(arguments.Text("root"), cancellationToken).ConfigureAwait(false);
        var search = await SearchAsync(filter, scope, limit, cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(search.Count > 0 ? search.Render() : await NothingFound.ExplainAsync(filter, scope, search, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<ElementSearch> SearchAsync(ElementFilter filter, SearchScope scope, int limit, CancellationToken cancellationToken)
    {
        var readings = FindQuery.Readings(filter.Query);
        var search = await scope.RunAsync(new ElementSearch(filter, readings[0], limit), cancellationToken).ConfigureAwait(false);

        for (var next = 1; next < readings.Count && search.Described is 0; next++)
            search = await scope.RunAsync(new ElementSearch(filter, readings[next], limit), cancellationToken).ConfigureAwait(false);

        return search;
    }
}
