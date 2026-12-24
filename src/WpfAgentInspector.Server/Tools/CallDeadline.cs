namespace WpfAgentInspector.Server.Tools;

internal static class CallDeadline
{
    private const int LongestWaitMs = 300_000;

    private static readonly TimeSpan Reply = TimeSpan.FromSeconds(90);

    public static TimeSpan For(ToolArguments arguments)
    {
        var pairs = arguments.Pairs;

        for (var index = 0; index < pairs.Count; index++)
        {
            if (pairs[index].Key is "timeoutMs" && int.TryParse(pairs[index].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var requested))
                return Reply + TimeSpan.FromMilliseconds(Math.Clamp(requested, 0, LongestWaitMs));
        }

        return Reply;
    }
}
