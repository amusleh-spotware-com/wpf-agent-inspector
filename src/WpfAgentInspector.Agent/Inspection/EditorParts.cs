using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace WpfAgentInspector.Agent.Inspection;

internal static class EditorParts
{
    private static readonly Assembly Framework = typeof(TextBoxBase).Assembly;

    public static bool Contains(object node)
    {
        if (node is not Visual visual || !DrawsText(visual))
            return false;

        for (var parent = VisualTreeHelper.GetParent(visual); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is TextBoxBase or PasswordBox)
                return true;

            if (!DrawsText(parent) && parent is not FrameworkElement { TemplatedParent: not null })
                return false;
        }

        return false;
    }

    private static bool DrawsText(DependencyObject node) =>
        node is not UIElement || node is AdornerLayer || (node.GetType() is var type && type.Assembly == Framework && !type.IsVisible);
}
