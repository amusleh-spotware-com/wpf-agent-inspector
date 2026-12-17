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
        Run run => run.Text,
        _ => null,
    };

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
