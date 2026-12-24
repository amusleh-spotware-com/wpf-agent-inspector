using System.Windows;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class ForceStateCommands
{
    private static readonly StringComparison[] Comparisons = [StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase];

    public static void Register(CommandRouter router) => router.Add("force_state", ForceAsync);

    private static async Task<CommandResult> ForceAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveAsync(arguments.Required("element"), cancellationToken).ConfigureAwait(false);
        var state = arguments.Text("state");
        var clear = arguments.Flag("clear");

        return CommandResult.Of(await Ui.OnAsync(target, () => Answer(target, state, clear), cancellationToken).ConfigureAwait(false));
    }

    private static string Answer(object target, string? state, bool clear)
    {
        var element = target as FrameworkElement ?? throw AgentErrors.Unsupported(Describe.Short(target) + " is not a FrameworkElement, so it has no style or template state", "pass a control or panel");

        if (state is not { Length: > 0 })
            return clear ? Clear(element) : List(element);

        return clear ? throw AgentErrors.Failed("pass state= or clear=true, not both", "call force_state clear=true first, then force the next state") : Force(element, state);
    }

    private static string Force(FrameworkElement element, string name)
    {
        var groups = VisualStates.GroupsOf(element);
        var before = ElementTriggers.Active(element);
        var change = Apply(element, name, groups);
        var fired = ElementTriggers.Active(element).Except(before, StringComparer.Ordinal).ToList();
        List<string> lines = ["forced " + name + " on " + Describe.Short(element) + ": " + change];

        lines.AddRange(fired.Count > 0 ? fired : ["0 triggers became ACTIVE", .. groups.Select(static group => group.Line())]);
        lines.Add(string.Equals(name, BuiltInStates.Disabled, StringComparison.OrdinalIgnoreCase) ? "it stays until clear=true" : "it stays until clear=true or until real input changes it");
        lines.Add("next: screenshot or audit_ui element=" + Handles.Label(element));

        return string.Join("\n", lines);
    }

    private static string Apply(FrameworkElement element, string name, List<StateGroup> groups)
    {
        foreach (var comparison in Comparisons)
        {
            if (BuiltInStates.Find(name, comparison) is { } builtIn)
                return ForcedStates.BuiltIn(element, builtIn);

            if (VisualStates.Find(groups, name, comparison) is { } visual)
                return ForcedStates.Visual(element, visual);
        }

        throw AgentErrors.Invalid("state", name, "one of " + string.Join(", ", BuiltInStates.Names.Concat(groups.SelectMany(static group => group.States).Select(static state => state.Name))));
    }

    private static string List(FrameworkElement element)
    {
        var tested = ElementTriggers.TestedStates(element).Select(state => BuiltInStates.IsOn(element, state) ? state + " (current)" : state).ToList();
        List<string> lines =
        [
            Describe.Short(element),
            "states its triggers test: " + (tested.Count > 0 ? string.Join(", ", tested) : "none of " + string.Join(", ", BuiltInStates.Names)),
            .. VisualStates.GroupsOf(element).Select(static group => group.Line()),
            "next: force_state element=" + Handles.Label(element) + " state=<one of these>",
        ];

        return string.Join("\n", lines);
    }

    private static string Clear(FrameworkElement element)
    {
        var restored = ForcedStates.Restore(element);

        return restored.Count > 0
            ? "restored on " + Describe.Short(element) + ": " + string.Join(", ", restored)
            : "0 forced states on " + Describe.Short(element);
    }
}
