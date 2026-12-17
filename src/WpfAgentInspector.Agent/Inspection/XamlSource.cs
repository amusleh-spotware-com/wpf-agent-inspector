using System.Windows;
using System.Windows.Diagnostics;

namespace WpfAgentInspector.Agent.Inspection;

internal static class XamlSource
{
    public const string Variable = "ENABLE_XAML_DIAGNOSTICS_SOURCE_INFO";

    private const string Pack = "pack://application:,,,/";
    private const string Component = ";component/";

    public static string Line(object target) =>
        target is DependencyObject node && VisualDiagnostics.GetXamlSourceInfo(node) is { SourceUri: { } uri } info
            ? Format(uri, info.LineNumber, info.LinePosition)
            : "source: unknown - start the app with launch, which records XAML positions, and build it in Debug";

    public static string Format(Uri uri, int line, int column) =>
        "source: " + Located(uri.IsAbsoluteUri && uri.IsFile ? uri.LocalPath : uri.OriginalString) + ":" + line.ToString(CultureInfo.InvariantCulture) + ":" + column.ToString(CultureInfo.InvariantCulture) + (Assembly(uri.OriginalString) is { Length: > 0 } assembly ? " in " + assembly : string.Empty);

    private static string Located(string source)
    {
        var component = source.IndexOf(Component, StringComparison.OrdinalIgnoreCase);

        return component < 0 ? source : source.Substring(component + Component.Length);
    }

    private static string Assembly(string source)
    {
        var start = source.IndexOf(Pack, StringComparison.OrdinalIgnoreCase);
        var end = source.IndexOf(Component, StringComparison.OrdinalIgnoreCase);

        return start < 0 || end < 0 ? string.Empty : source.Substring(start + Pack.Length, end - start - Pack.Length);
    }
}
