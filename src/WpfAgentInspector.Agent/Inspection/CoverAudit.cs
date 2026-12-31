using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class CoverReport
{
    private readonly FoldedFindings findings = new();

    public bool Add(UIElement control, DependencyObject cover)
    {
        var isNew = !findings.TryFold(cover);

        if (isNew)
            findings.Add(cover, Describe.Short(control) + " is covered by " + Describe.Short(cover));

        return isNew;
    }

    public int Controls => findings.Uses;

    public IEnumerable<string> Lines(int limit)
    {
        if (findings.Kinds > 0)
            yield return Texts.Invariant($"covered controls: {findings.Uses} (a user's click at the centre does not reach the control):");

        foreach (var line in findings.Lines().Take(limit))
            yield return "  " + line;

        if (findings.Kinds > limit)
            yield return Texts.Invariant($"  ... {findings.Kinds - limit} more - raise max= or pass element=");
    }
}

internal static class CoverAudit
{
    public static bool Check(FrameworkElement element, CoverReport report) =>
        IsOperated(element) && MouseCover.Over(element) is { } cover && report.Add(element, cover);

    private static bool IsOperated(FrameworkElement element) =>
        element is { IsEnabled: true, TemplatedParent: not Control } and (ButtonBase or TextBoxBase or PasswordBox or ComboBox or Slider);
}
