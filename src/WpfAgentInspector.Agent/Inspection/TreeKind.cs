using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace WpfAgentInspector.Agent.Inspection;

internal enum TreeKind
{
    Visual,
    Logical,
    Automation,
}

internal static class TreeChildren
{
    public static TreeKind Parse(string? text) => text?.ToUpperInvariant() switch
    {
        null or "" or "VISUAL" => TreeKind.Visual,
        "LOGICAL" => TreeKind.Logical,
        "AUTOMATION" or "UIA" => TreeKind.Automation,
        _ => throw Hosting.AgentErrors.Invalid("tree", text, "visual, logical or automation"),
    };

    public static IEnumerable<object> Of(object node, TreeKind kind) => kind switch
    {
        TreeKind.Logical => LogicalChildren(node),
        _ => VisualChildren(node),
    };

    public static IEnumerable<object> VisualChildren(object node)
    {
        if (node is not (System.Windows.Media.Visual or Visual3D))
            yield break;

        var parent = (DependencyObject)node;
        var count = VisualTreeHelper.GetChildrenCount(parent);

        for (var index = 0; index < count; index++)
            yield return VisualTreeHelper.GetChild(parent, index);
    }

    public static IEnumerable<object> LogicalChildren(object node) =>
        node is DependencyObject dependency
            ? LogicalTreeHelper.GetChildren(dependency).Cast<object>().Where(static child => child is DependencyObject)
            : [];

    public static DependencyObject? Parent(DependencyObject node) =>
        node is System.Windows.Media.Visual or Visual3D ? VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
}
