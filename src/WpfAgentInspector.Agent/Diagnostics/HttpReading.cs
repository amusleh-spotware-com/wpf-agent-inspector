#if NET
namespace WpfAgentInspector.Agent.Diagnostics;

internal readonly record struct HttpReading(HttpExchange Exchange, HttpOutcome? Outcome)
{
    public LogLine ToLine() => Exchange.ToLine(Outcome);
}
#endif
