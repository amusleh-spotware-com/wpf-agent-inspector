using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows;

namespace WpfLens.Agent.Inspection;

internal sealed record TreeOptions(TreeKind Kind, int Depth, int Limit, bool Parts);

internal sealed class TreeWriter(TreeOptions options)
{
    private static readonly PatternInterface[] Patterns =
    [
        PatternInterface.Invoke, PatternInterface.Toggle, PatternInterface.ExpandCollapse, PatternInterface.SelectionItem,
        PatternInterface.Selection, PatternInterface.Value, PatternInterface.RangeValue, PatternInterface.Scroll,
        PatternInterface.ScrollItem, PatternInterface.Window,
    ];

    private readonly StringBuilder output = new(4096);

    public int Count { get; private set; }

    public bool Truncated { get; private set; }

    public void Write(object node, int level, string? suffix)
    {
        if (options.Kind is TreeKind.Automation)
            WriteAutomation(node, level, suffix);
        else
            WriteNode(node, level, suffix, isRoot: true);
    }

    public string Render(int roots)
    {
        var summary = Count.ToString(CultureInfo.InvariantCulture) + " nodes" + (roots > 1 ? " in " + roots.ToString(CultureInfo.InvariantCulture) + " roots" : string.Empty);

        if (Truncated)
            summary += " truncated at limit=" + options.Limit.ToString(CultureInfo.InvariantCulture) + " - narrow with element= or depth=";

        return summary + "\n" + output.ToString().TrimEnd('\n');
    }

    private void WriteNode(object node, int level, string? suffix, bool isRoot)
    {
        if (Count >= options.Limit)
        {
            Truncated = true;
            return;
        }

        var shown = isRoot || options.Parts || options.Kind is TreeKind.Logical || !Describe.IsTemplatePart(node);
        var children = TreeChildren.Of(node, options.Kind).ToList();
        var childLevel = shown ? level + 1 : level;

        if (shown)
            Line(level, Describe.Node(node) + suffix + (childLevel > options.Depth && children.Count > 0 ? " +" + children.Count.ToString(CultureInfo.InvariantCulture) : string.Empty));

        if (childLevel > options.Depth)
            return;

        foreach (var child in children)
            WriteNode(child, childLevel, null, isRoot: false);
    }

    private void WriteAutomation(object node, int level, string? suffix)
    {
        if (PeerOf(node) is { } peer)
        {
            WritePeer(peer, level, suffix);
            return;
        }

        foreach (var child in TreeChildren.VisualChildren(node))
            WriteAutomation(child, level, suffix);
    }

    private void WritePeer(AutomationPeer peer, int level, string? suffix)
    {
        if (Count >= options.Limit)
        {
            Truncated = true;
            return;
        }

        var children = peer.GetChildren() ?? [];

        Line(level, PeerLine(peer) + suffix + (level >= options.Depth && children.Count > 0 ? " +" + children.Count.ToString(CultureInfo.InvariantCulture) : string.Empty));

        if (level >= options.Depth)
            return;

        foreach (var child in children)
            WritePeer(child, level + 1, null);
    }

    private void Line(int level, string text)
    {
        output.Append(' ', level * 2).Append(text).Append('\n');
        Count++;
    }

    public static AutomationPeer? ItemPeerOf(object node)
    {
        if (node is not DependencyObject container || System.Windows.Controls.ItemsControl.ItemsControlFromItemContainer(container) is not { } owner)
            return null;

        var item = owner.ItemContainerGenerator.ItemFromContainer(container);

        return UIElementAutomationPeer.CreatePeerForElement(owner)?.GetChildren()?.OfType<ItemAutomationPeer>().FirstOrDefault(peer => Equals(peer.Item, item));
    }

    public static AutomationPeer? PeerOf(object node) => node switch
    {
        UIElement element => UIElementAutomationPeer.CreatePeerForElement(element),
        ContentElement content => ContentElementAutomationPeer.CreatePeerForElement(content),
        _ => null,
    };

    public static string PeerLine(AutomationPeer peer)
    {
        var owner = peer switch
        {
            UIElementAutomationPeer element => Describe.Short(element.Owner),
            ItemAutomationPeer item => "item " + ValueText.Format(item.Item, 30),
            _ => Handles.Label(peer) + " " + peer.GetType().Name,
        };
        var builder = new StringBuilder(owner, 96).Append(' ').Append(peer.GetAutomationControlType());

        if (peer.GetName() is { Length: > 0 } name)
            builder.Append(' ').Append(Texts.Quote(name, 40));

        if (peer.GetAutomationId() is { Length: > 0 } id)
            builder.Append(" @").Append(id);

        var supported = Patterns.Where(pattern => peer.GetPattern(pattern) is not null).Select(static pattern => pattern.ToString()).ToArray();

        return supported.Length is 0 ? builder.ToString() : builder.Append(" [").Append(string.Join(",", supported)).Append(']').ToString();
    }
}
