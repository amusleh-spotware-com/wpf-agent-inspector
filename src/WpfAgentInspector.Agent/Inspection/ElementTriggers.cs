using System.Windows;
using System.Windows.Controls;

namespace WpfAgentInspector.Agent.Inspection;

internal static class ElementTriggers
{
    public static List<string> Active(FrameworkElement element) =>
        [.. Collect(element).Select(owned => "  " + TriggerText.Of(owned.Trigger, element, owned.Template)).Where(static line => TextScan.ContainsOrdinal(line, "  ACTIVE"))];

    public static List<string> TestedStates(FrameworkElement element)
    {
        var tested = Collect(element).SelectMany(static owned => Properties(owned.Trigger)).Select(BuiltInStates.TestedBy).ToList();

        return [.. BuiltInStates.Names.Where(tested.Contains)];
    }

    private static IEnumerable<OwnedTrigger> Collect(FrameworkElement element)
    {
        for (var style = element.Style; style is not null; style = style.BasedOn)
        {
            foreach (var trigger in style.Triggers)
                yield return new OwnedTrigger(trigger, null);
        }

        if (element is not Control { Template: { } template })
            yield break;

        foreach (var trigger in template.Triggers)
            yield return new OwnedTrigger(trigger, template);
    }

    private static IEnumerable<DependencyProperty?> Properties(TriggerBase trigger) => trigger switch
    {
        Trigger { SourceName: null or "" } single => [single.Property],
        MultiTrigger multi => multi.Conditions.Where(static condition => condition.SourceName is null or "").Select(static condition => condition.Property),
        _ => [],
    };

    private sealed record OwnedTrigger(TriggerBase Trigger, FrameworkTemplate? Template);
}
