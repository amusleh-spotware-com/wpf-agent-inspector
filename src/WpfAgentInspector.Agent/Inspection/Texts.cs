using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace WpfAgentInspector.Agent.Inspection;

internal static class Texts
{
    public static string? Of(object node) => node switch
    {
        PasswordBox => null,
        TextBox box => box.Text,
        TextBlock block => block.Text,
        AccessText access => access.Text,
        Window window => window.Title,
        HeaderedContentControl { Header: string header } => header,
        HeaderedItemsControl { Header: string header } => header,
        ContentControl { Content: string content } => content,
        ContentControl { Content: not null and not UIElement } control => FirstText(control),
        Run run => run.Text,
        _ => null,
    };

        private const int FirstTextBudget = 40;

        private static string? FirstText(DependencyObject root)
        {
            var pending = new Queue<DependencyObject>();

            pending.Enqueue(root);

            for (var visited = 0; pending.Count > 0 && visited < FirstTextBudget; visited++)
            {
                var node = pending.Dequeue();

                if (!ReferenceEquals(node, root) && node is TextBlock { Text.Length: > 0 } or AccessText { Text.Length: > 0 })
                    return node is TextBlock block ? block.Text : ((AccessText)node).Text;

                foreach (var child in Inspection.TreeChildren.VisualChildren(node).OfType<DependencyObject>())
                    pending.Enqueue(child);
            }

            return null;
        }

    public static string Quote(string text, int max)
    {
        var builder = new StringBuilder(Math.Min(text.Length, max) + 4);

        builder.Append('"');

        foreach (var character in text)
        {
            if (builder.Length > max)
            {
                builder.Append('…');
                break;
            }

            builder.Append(Escape(character));
        }

        return builder.Append('"').ToString();
    }

    public static string Clip(string text, int max) => TextScan.Clip(text, max);

    public static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    public static string Integer(double value) =>
        double.IsNaN(value) ? "Auto" : double.IsInfinity(value) ? "∞" : Math.Round(value).ToString(CultureInfo.InvariantCulture);

    private static string Escape(char character) => character switch
    {
        '\n' => "\\n",
        '\r' => "\\r",
        '\t' => "\\t",
        '"' => "\\\"",
        _ => character.ToString(),
    };
}
