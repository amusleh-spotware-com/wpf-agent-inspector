#if NET
using System.Diagnostics;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed record HttpOutcome(int? Status, string? Error, TimeSpan Elapsed);

internal sealed class HttpExchange(long sequence, string request)
{
    private readonly long started = Stopwatch.GetTimestamp();
    private readonly DateTime utc = DateTime.UtcNow;
    private HttpOutcome? outcome;

    public void Complete(int? status, string? error) =>
        Interlocked.CompareExchange(ref outcome, new HttpOutcome(status, error, Stopwatch.GetElapsedTime(started)), null);

    public LogLine ToLine() => Volatile.Read(ref outcome) switch
    {
        null => Line("running", Texts.Invariant($"running {Stopwatch.GetElapsedTime(started).TotalSeconds:0.0}s")),
        { Status: { } status, Elapsed: var elapsed } => Line(Texts.Invariant($"{status}"), Texts.Invariant($"{status} {elapsed.TotalMilliseconds:0}ms")),
        { Error: { } error, Elapsed: var elapsed } => Line("failed: " + error, Texts.Invariant($"failed after {elapsed.TotalMilliseconds:0}ms: {error}")),
        { Elapsed: var elapsed } => Line("canceled", Texts.Invariant($"canceled after {elapsed.TotalMilliseconds:0}ms")),
    };

    private LogLine Line(string result, string detail) => new(sequence, utc, request + " " + result, request + " " + detail);
}
#endif
