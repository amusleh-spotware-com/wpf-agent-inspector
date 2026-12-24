using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls.Primitives;

namespace WpfAgentInspector.Agent.Inspection;

internal static class PatternState
{
    private static readonly StateReader[] Readers =
    [
        new(PatternInterface.Toggle, static provider => provider is IToggleProvider toggle ? "toggle=" + toggle.ToggleState : null),
        new(PatternInterface.ExpandCollapse, static provider => provider is IExpandCollapseProvider expand ? "expand=" + expand.ExpandCollapseState : null),
        new(PatternInterface.SelectionItem, static provider => provider is ISelectionItemProvider selection ? "selected=" + selection.IsSelected : null),
        new(PatternInterface.RangeValue, static provider => provider is IRangeValueProvider range ? Texts.Invariant($"range={range.Value:0.###}") : null),
        new(PatternInterface.Scroll, static provider => provider is IScrollProvider scroll ? Scrolled(scroll) : null),
    ];

    public static AutomationPeer? PeerOf(object target) => TreeWriter.ItemPeerOf(target) ?? TreeWriter.PeerOf(target);

    public static string Of(object target)
    {
        var peer = PeerOf(target);

        return string.Join(" ", Own(target).Concat(Readers.Select(reader => peer?.GetPattern(reader.Pattern) is { } provider ? reader.Read(provider) : null).OfType<string>()));
    }

    private static string[] Own(object target) => target switch
    {
        Window window => ["state=" + window.WindowState],
        Selector selector => ["selectedIndex=" + Texts.Integer(selector.SelectedIndex)],
        _ => [],
    };

    private static string? Scrolled(IScrollProvider provider) => provider switch
    {
        { VerticallyScrollable: true, HorizontallyScrollable: true } => Texts.Invariant($"scroll={provider.VerticalScrollPercent:0.#}% scrollX={provider.HorizontalScrollPercent:0.#}%"),
        { VerticallyScrollable: true } => Texts.Invariant($"scroll={provider.VerticalScrollPercent:0.#}%"),
        { HorizontallyScrollable: true } => Texts.Invariant($"scrollX={provider.HorizontalScrollPercent:0.#}%"),
        _ => null,
    };

    private sealed record StateReader(PatternInterface Pattern, Func<object, string?> Read);
}
