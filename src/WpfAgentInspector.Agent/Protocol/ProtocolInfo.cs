namespace WpfAgentInspector.Protocol;

internal static class ProtocolInfo
{
    public const int Version = 1;

    public const string PipePrefix = "wpf-agent-inspector-";

    public const string CancelCommand = "cancel_request";

    public const int StartFailed = 3;

    public static string PipeName(int processId) => PipePrefix + processId.ToString(CultureInfo.InvariantCulture);

    public static string OwnershipName(int processId) => "Local\\wpf-agent-inspector-agent-" + processId.ToString(CultureInfo.InvariantCulture);
}
