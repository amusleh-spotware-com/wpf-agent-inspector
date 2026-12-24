#if NET
namespace WpfAgentInspector.Agent.Diagnostics;

internal static class HttpAddress
{
    public static string Redact(Uri? address) => address switch
    {
        null => "(no address)",
        { IsAbsoluteUri: false } => "(relative address)",
        _ => address.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped) + ParameterNames(address.Query),
    };

    private static string ParameterNames(string query) =>
        query.Length < 2 ? string.Empty : "?" + string.Join('&', query[1..].Split('&', StringSplitOptions.RemoveEmptyEntries).Select(NameOf));

    private static string NameOf(string parameter) =>
        parameter.IndexOf('=', StringComparison.Ordinal) is >= 0 and var end ? parameter[..(end + 1)] : "*";
}
#endif
