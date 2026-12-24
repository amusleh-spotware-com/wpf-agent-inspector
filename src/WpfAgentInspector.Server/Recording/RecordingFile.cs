using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WpfAgentInspector.Server.Recording;

internal static class RecordingFile
{
    private const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Write(RecordedFlow flow) =>
        JsonSerializer.Serialize(new Document(CurrentVersion, flow.App, flow.Executable, [.. flow.Steps.Select(static step => new Step(step.Tool, new Dictionary<string, string>(step.Arguments, StringComparer.Ordinal), step.Blocker))]), Options);

    public static RecordedFlow Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Document>(json, Options) is { Version: CurrentVersion, Steps: { } steps } document
                ? new RecordedFlow(document.App ?? string.Empty, document.Executable, [.. steps.Select(Loaded)])
                : throw Unreadable("it has no version 1 steps");
        }
        catch (JsonException exception)
        {
            throw Unreadable(exception.Message);
        }
    }

    public static async Task<RecordedFlow> LoadAsync(string path, CancellationToken cancellationToken) =>
        File.Exists(path)
            ? Read(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false))
            : throw new ServerException("FileNotFound", "no recording at " + Path.GetFullPath(path), "write one with record action=export path=<file>.json, or omit path= to replay this server's own recording");

    public static async Task<string> SaveAsync(string path, string content, CancellationToken cancellationToken)
    {
        var full = Path.GetFullPath(path);

        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, content, cancellationToken).ConfigureAwait(false);

        return full;
    }

    private static RecordedStep Loaded(Step step) =>
        step is { Tool: { } tool, Arguments: { } arguments } && StepBuilder.IsRecordable(tool)
            ? new RecordedStep(tool, [.. arguments], step.Blocker)
            : throw Unreadable("'" + step.Tool + "' is not a step record can replay");

    private static ServerException Unreadable(string reason) =>
        new("InvalidRecording", "the file is not a recording: " + reason, "pass a file written by record action=export format=json");

    private sealed record Document(int Version, string? App, string? Executable, IReadOnlyList<Step>? Steps);

    private sealed record Step(string? Tool, Dictionary<string, string>? Arguments, string? Blocker);
}
