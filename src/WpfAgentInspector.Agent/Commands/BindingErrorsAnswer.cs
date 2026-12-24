using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal sealed record BindingErrorsAnswer(List<BrokenBinding> Live, List<TracedLine> Traced, bool Verbose, int Max)
{
    public string Render()
    {
        var fresh = Verbose ? Traced : [.. Traced.Where(line => !RepeatsLive(line))];
        var shown = Verbose ? fresh : TraceFold.Fold(fresh);
        var lines = Live.Select(static binding => binding.Line).Concat(shown.Select(static line => line.Render())).ToList();
        var header = Texts.Invariant($"{Live.Count} broken bindings in the live tree, {Traced.Count} binding errors traced since the agent started")
            + NotListed(Traced.Count - fresh.Count, fresh.Count - shown.Count, lines.Count - Max);

        return string.Join("\n", new[] { header }.Concat(lines.Take(Max)));
    }

    private bool RepeatsLive(TracedLine line) =>
        Live.Any(binding => binding.Targets.Any(target => target.Repeats(line.Text)));

    private string NotListed(int repeats, int folded, int cut)
    {
        var parts = new List<string>();

        if (repeats > 0)
            parts.Add(Texts.Invariant($"{repeats} traced for a live binding"));

        if (folded > 0)
            parts.Add(Texts.Invariant($"{folded} folded into a line of the same shape"));

        if (cut > 0)
            parts.Add(Texts.Invariant($"{cut} past max={Max}"));

        return parts.Count is 0 ? string.Empty : " - not listed: " + string.Join(", ", parts) + "; verbose=true lists every line";
    }
}
