using System.Windows;
using System.Windows.Automation;

namespace WpfAgentInspector.Agent.Inspection;

internal static class Describe
{
    public static string Node(object node) => ElementState.Of(node).Line();

    public static string Short(object node) => ElementState.Named(node).Identity();

    public static string? NameOf(object node) => node switch
    {
        FrameworkElement { Name.Length: > 0 } element => element.Name,
        FrameworkContentElement { Name.Length: > 0 } content => content.Name,
        _ => null,
    };

    public static string? AutomationIdOf(object node) =>
        node is DependencyObject dependency && AutomationProperties.GetAutomationId(dependency) is { Length: > 0 } id ? id : null;

    public static bool IsTemplatePart(object node) => node is FrameworkElement { TemplatedParent: not null } || EditorParts.Contains(node);
}
