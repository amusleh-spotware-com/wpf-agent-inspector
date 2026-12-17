namespace WpfAgentInspector.Agent.Hosting;

internal static class FaultHooks
{
    public const string SlowHelloVariable = "WPF_AGENT_INSPECTOR_FAULT_SLOW_HELLO_MS";

    private const int MaxDelay = 60000;

    private static readonly TimeSpan SlowHello = Milliseconds(Environment.GetEnvironmentVariable(SlowHelloVariable));

    public static Task SlowHelloAsync(DateTime startedUtc, CancellationToken cancellationToken)
    {
        var remaining = startedUtc + SlowHello - DateTime.UtcNow;

        return remaining > TimeSpan.Zero ? Task.Delay(remaining, cancellationToken) : Task.CompletedTask;
    }

    public static TimeSpan Milliseconds(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds) ? TimeSpan.FromMilliseconds(Math.Min(milliseconds, MaxDelay)) : TimeSpan.Zero;
}
