using System.Diagnostics;

namespace WpfAgentInspector.Server.Sessions;

internal static class CoreRuntime
{
    public static string Version(string coreclr)
    {
        var folder = Path.GetFileName(Path.GetDirectoryName(coreclr)) ?? string.Empty;
        var dash = folder.IndexOf('-');

        return System.Version.TryParse(dash < 0 ? folder : folder[..dash], out _) ? folder : ProductVersion(coreclr);
    }

    private static string ProductVersion(string coreclr)
    {
        var product = FileVersionInfo.GetVersionInfo(coreclr).ProductVersion ?? string.Empty;
        var plus = product.IndexOf('+');

        return plus < 0 ? product : product[..plus];
    }
}
