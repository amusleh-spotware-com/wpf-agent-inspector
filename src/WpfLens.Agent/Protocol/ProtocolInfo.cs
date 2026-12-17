namespace WpfLens.Protocol;

internal static class ProtocolInfo
{
    public const int Version = 1;

    public const string PipePrefix = "wpflens-";

    public static string PipeName(int processId) => PipePrefix + processId.ToString(CultureInfo.InvariantCulture);

    public static string OwnershipName(int processId) => "Local\\wpflens-agent-" + processId.ToString(CultureInfo.InvariantCulture);
}
