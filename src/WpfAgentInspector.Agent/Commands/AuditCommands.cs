using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class AuditCommands
{
    public static void Register(CommandRouter router) => router.Add("audit_ui", AuditAsync);

    private static async Task<CommandResult> AuditAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var report = new AuditReport(arguments.Integer("max", 20, 1, 200));

        foreach (var scope in await ScopesAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false))
            await Ui.OnAsync(scope, () => UiAudit.Run(scope, report), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(report.Render());
    }

    private static async Task<IReadOnlyList<object>> ScopesAsync(string? selector, CancellationToken cancellationToken)
    {
        if (selector is { Length: > 0 })
            return [await ElementSelector.ResolveAsync(selector, cancellationToken).ConfigureAwait(false)];

        var roots = await UiRoots.AllAsync(includeHidden: false, cancellationToken).ConfigureAwait(false);

        return roots.Count is 0 ? throw AgentErrors.NoWindow() : [.. roots.Where(static root => !root.IsPopup).Select(static root => (object)root.Visual)];
    }
}
