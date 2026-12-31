using System.Diagnostics;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed class CallerBudget
{
    public const int PerSecond = 250;
    public const int Every = 100;
    public const string Skipped = " caller=skipped";

#if NET9_0_OR_GREATER
    private readonly Lock gate = new();
#else
    private readonly object gate = new();
#endif
    private long opened;
    private int asked;

    public string Read() => Allows(Stopwatch.GetTimestamp()) ? " by " + AppFrames.Caller() : Skipped;

    public bool Allows(long now)
    {
        lock (gate)
        {
            if (asked is 0 || now - opened >= Stopwatch.Frequency)
            {
                opened = now;
                asked = 0;
            }

            asked++;

            return asked <= PerSecond || asked % Every is 0;
        }
    }
}
