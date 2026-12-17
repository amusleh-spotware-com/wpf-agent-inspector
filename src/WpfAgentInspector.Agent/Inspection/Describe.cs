using System.Windows;
using System.Windows.Automation;

namespace WpfAgentInspector.Agent.Inspection;

internal static class Describe
{
    private const int TextLimit = 40;

    public static string Node(object node)
    {
        var builder = new StringBuilder(96);

        builder.Append(Handles.Label(node)).Append(' ').Append(node.GetType().Name);
        AppendIdentity(builder, node);

        if (Texts.Of(node) is { Length: > 0 } text)
            builder.Append(' ').Append(Texts.Quote(text, TextLimit));

        AppendSize(builder, node);
        AppendFlags(builder, node);

        return builder.ToString();
    }

    public static string Short(object node)
    {
        var builder = new StringBuilder(48);

        builder.Append(Handles.Label(node)).Append(' ').Append(node.GetType().Name);
        AppendIdentity(builder, node);

        return builder.ToString();
    }

    public static string? NameOf(object node) => node switch
    {
        FrameworkElement { Name.Length: > 0 } element => element.Name,
        FrameworkContentElement { Name.Length: > 0 } content => content.Name,
        _ => null,
    };

    public static string? AutomationIdOf(object node) =>
        node is DependencyObject dependency && AutomationProperties.GetAutomationId(dependency) is { Length: > 0 } id ? id : null;

    public static bool IsTemplatePart(object node) => node is FrameworkElement { TemplatedParent: not null };

    private static void AppendIdentity(StringBuilder builder, object node)
    {
        var name = NameOf(node);

        if (name is not null)
            builder.Append(" #").Append(name);

        if (AutomationIdOf(node) is { } automationId && automationId != name)
            builder.Append(" @").Append(automationId);
    }

    private static void AppendSize(StringBuilder builder, object node)
    {
        var size = node switch
        {
            FrameworkElement element => new Size(element.ActualWidth, element.ActualHeight),
            UIElement element => element.RenderSize,
            _ => Size.Empty,
        };

        if (!size.IsEmpty)
            builder.Append(' ').Append(Texts.Integer(size.Width)).Append('x').Append(Texts.Integer(size.Height));
    }

    private static void AppendFlags(StringBuilder builder, object node)
    {
        if (node is not UIElement element)
            return;

        builder.Append(element.Visibility switch
        {
            Visibility.Hidden => " hidden",
            Visibility.Collapsed => " collapsed",
            _ => string.Empty,
        });

        if (!element.IsEnabled)
            builder.Append(" disabled");

        if (element.IsKeyboardFocused)
            builder.Append(" focused");
    }
}
