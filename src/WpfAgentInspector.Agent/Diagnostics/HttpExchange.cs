#if NET
using System.Diagnostics;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed record HttpOutcome(long Sequence, int? Status, string? Error, TimeSpan Elapsed);

internal sealed class HttpExchange(long sequence, string request)
{
    private readonly long started = Stopwatch.GetTimestamp();
    private readonly DateTime utc = DateTime.UtcNow;

    public HttpOutcome? Outcome { get; private set; }

    public void Complete(long ended, int? status, string? error) => Outcome ??= new HttpOutcome(ended, status, error, Stopwatch.GetElapsedTime(started));

    public LogLine ToLine(HttpOutcome? outcome) => outcome switch
    {
        null => Line(null, "running", Texts.Invariant($"running {Stopwatch.GetElapsedTime(started).TotalSeconds:0.0}s")),
        { Status: { } status, Elapsed: var elapsed } => Line(outcome, Texts.Invariant($"{status}"), Texts.Invariant($"{status} {elapsed.TotalMilliseconds:0}ms")),
        { Error: { } error, Elapsed: var elapsed } => Line(outcome, "failed: " + error, Texts.Invariant($"failed after {elapsed.TotalMilliseconds:0}ms: {error}")),
        { Elapsed: var elapsed } => Line(outcome, "canceled", Texts.Invariant($"canceled after {elapsed.TotalMilliseconds:0}ms")),
    };

    private LogLine Line(HttpOutcome? outcome, string result, string detail) =>
        new(outcome?.Sequence ?? sequence, utc, request + " " + result, request + " " + detail, outcome is null ? null : sequence);
}
#endif
