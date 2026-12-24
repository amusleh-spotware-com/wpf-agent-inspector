using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal static class HealthVerdict
{
    private const double BlockedLimit = 100;
    private const double SlowLimit = 50;
    private const double FrameLimit = 30;
    private const int ObjectLimit = 9000;

    public static string Of(IEnumerable<ThreadHealth> threads, ProcessHealth process, int seconds)
    {
        var findings = threads.SelectMany(OfThread).Concat(OfProcess(process, seconds)).ToList();

        return "verdict: " + (findings.Count is 0 ? "ok" : string.Join("; ", findings));
    }

    private static IEnumerable<string> OfThread(ThreadHealth thread)
    {
        var (median, worst, _, stillBlocked) = thread.Latency;

        if (worst >= BlockedLimit)
            yield return Texts.Invariant($"{thread.Name} {(stillBlocked ? "still blocked after" : "blocked")} {worst:0} ms (limit {BlockedLimit:0})");
        else if (thread.Frames.LongestGap >= BlockedLimit)
            yield return Texts.Invariant($"{thread.Name} showed no new frame for {thread.Frames.LongestGap:0} ms (limit {BlockedLimit:0})");

        if (median >= SlowLimit && !stillBlocked)
            yield return Texts.Invariant($"{thread.Name} answers input in {median:0} ms at the median (limit {SlowLimit:0})");

        if (thread.Frames.PerSecond is > 0 and < FrameLimit)
            yield return Texts.Invariant($"{thread.Name} renders {thread.Frames.PerSecond:0} fps (limit {FrameLimit:0})");
    }

    private static IEnumerable<string> OfProcess(ProcessHealth process, int seconds)
    {
        if (process.Collections.Gen2 > seconds)
            yield return Texts.Invariant($"{process.Collections.Gen2} gen2 collections in {seconds} s (limit 1 per second)");

        if (process.Native.Gdi >= ObjectLimit)
            yield return Texts.Invariant($"{process.Native.Gdi} GDI objects (limit {ObjectLimit}, Windows stops the app at 10000)");

        if (process.Native.User >= ObjectLimit)
            yield return Texts.Invariant($"{process.Native.User} USER objects (limit {ObjectLimit}, Windows stops the app at 10000)");
    }
}
