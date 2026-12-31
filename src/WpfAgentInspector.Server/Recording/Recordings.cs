using System.Collections.Concurrent;

namespace WpfAgentInspector.Server.Recording;

internal sealed class AppRecording(int processId, string name, string? executable)
{
    public const int Limit = 500;

    private static int created;

    private readonly Lock gate = new();
    private readonly List<RecordedStep> steps = [];
    private volatile bool running = true;
    private int dropped;

    public int ProcessId { get; } = processId;

    public string Name { get; } = name;

    public int Order { get; } = Interlocked.Increment(ref created);

    public bool Running => running;

    public void Stop() => running = false;

    public void Add(RecordedStep step)
    {
        lock (gate)
        {
            if (steps.Count < Limit)
                steps.Add(step);
            else
                dropped++;
        }
    }

    public RecordedFlow Flow()
    {
        lock (gate)
            return new RecordedFlow(Name, executable, [.. steps]);
    }

    public string Header()
    {
        lock (gate)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{(running ? "recording" : "stopped")} {ProcessId} {Name} - {steps.Count} steps")
                + (dropped > 0 ? string.Create(CultureInfo.InvariantCulture, $", {dropped} more not recorded: a recording holds {Limit} - export it and start a new one") : string.Empty);
        }
    }

    public string Render() => Header() + string.Concat(Flow().Steps.Index().Select(static entry => Line(entry.Index + 1, entry.Item)));

    private static string Line(int number, RecordedStep step) =>
        "\n" + number.ToString(CultureInfo.InvariantCulture) + " " + step.Render() + step.Blocker switch
        {
            null => string.Empty,
            StepBuilder.Unrecorded => " (replay needs its text in texts=)",
            var blocker => " (cannot replay: " + blocker + ")",
        };
}

internal sealed class Recordings
{
    private readonly ConcurrentDictionary<int, AppRecording> recordings = new();

    public AppRecording? Running(int processId) => recordings.TryGetValue(processId, out var recording) && recording.Running ? recording : null;

    public AppRecording Start(int processId, string name, string? executable) =>
        recordings[processId] = new AppRecording(processId, name, executable);

    public AppRecording? OfProcess(int processId) => recordings.GetValueOrDefault(processId);

    public AppRecording? LatestOf(string name) =>
        recordings.Values.Where(recording => IsNamed(recording, name)).MaxBy(static recording => recording.Order);

    public AppRecording? Only(string? app) =>
        recordings.Values.Where(recording => app is not { Length: > 0 } || IsNamed(recording, app) || recording.ProcessId.ToString(CultureInfo.InvariantCulture) == app).ToList() is [var only] ? only : null;

    private static bool IsNamed(AppRecording recording, string name) => string.Equals(recording.Name, name, StringComparison.OrdinalIgnoreCase);
}
