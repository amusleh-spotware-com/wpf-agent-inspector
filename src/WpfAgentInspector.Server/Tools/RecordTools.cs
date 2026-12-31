using System.ComponentModel;
using System.Diagnostics;
using ModelContextProtocol.Server;
using WpfAgentInspector.Server.Recording;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class RecordTools
{
    [McpServerTool(Name = "record"), Description("Turn what you just did in the app into a repeatable test instead of writing one by hand. action=start, then operate the app: every successful interact, send_input, set_focus, set_property, invoke_method, wait_for and passing assert becomes a step, with eN ids replaced by selectors that survive a restart and the text of password boxes, and of calls that name a password, secret or token, left out - read an export before you commit it. action=read lists the steps, action=stop ends recording. action=replay runs them again, also in a freshly launched app, stops at the first failure and answers PASS n steps or FAIL step k of n; a step whose text was left out needs it in texts=, and without it no step runs. action=export path= writes them as json (replay it later with path=) or format=xunit, a self-contained xUnit + FlaUI test.")]
    public static Task<string> Record(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("start, stop, read (default), replay or export.")] string? action = null,
        [Description("With export, the file to write; with replay, an exported json file instead of this server's own recording.")] string? path = null,
        [Description("With export: json (default) or xunit.")] string? format = null,
        [Description("With replay: the texts the recording left out, each <step number>=<text>, e.g. 10=my password. Repeat a number for each argument of an invoke_method step. Not written to the recording; a failure that would show one is answered without its details.")] string[]? texts = null,
        CancellationToken cancellationToken = default) =>
        ToolBoundary.RunAsync(() => RecordActions.RunAsync(gateway, new RecordRequest(app, action, path, format, texts ?? []), cancellationToken));
}

internal sealed record RecordRequest(string? App, string? Action, string? Path, string? Format, IReadOnlyList<string> Texts);

internal static class RecordActions
{
    public static Task<string> RunAsync(AgentGateway gateway, RecordRequest request, CancellationToken cancellationToken) => request.Action?.ToUpperInvariant() switch
    {
        "REPLAY" => ReplayAsync(gateway, request, cancellationToken),
        _ when request.Texts.Count > 0 => throw SuppliedTextErrors.OnlyForReplay(),
        null or "" or "READ" => Task.FromResult(Recorded(gateway, request.App).Render()),
        "START" => StartAsync(gateway, request.App, cancellationToken),
        "STOP" => Task.FromResult(Stop(Recorded(gateway, request.App))),
        "EXPORT" => ExportAsync(Recorded(gateway, request.App), request, cancellationToken),
        _ => throw Invalid("action", request.Action, "start, stop, read, replay or export"),
    };

    private static async Task<string> StartAsync(AgentGateway gateway, string? app, CancellationToken cancellationToken)
    {
        var session = await gateway.Sessions.ResolveAsync(app, cancellationToken).ConfigureAwait(false);

        return gateway.Recordings.Start(session.ProcessId, session.Name, ExecutableOf(session.ProcessId)).Header();
    }

    private static string Stop(AppRecording recording)
    {
        recording.Stop();

        return recording.Header() + "\nnext: record action=replay, or action=export path=<file>";
    }

    private static async Task<string> ReplayAsync(AgentGateway gateway, RecordRequest request, CancellationToken cancellationToken)
    {
        var session = await gateway.Sessions.ResolveAsync(request.App, cancellationToken).ConfigureAwait(false);
        var flow = request.Path is { Length: > 0 } path
            ? await RecordingFile.LoadAsync(path, cancellationToken).ConfigureAwait(false)
            : (gateway.Recordings.OfProcess(session.ProcessId) ?? gateway.Recordings.LatestOf(session.Name) ?? throw NothingRecorded()).Flow();

        var steps = Filled(flow).Steps;

        return await FlowReplay.RunAsync(steps, SuppliedTexts.For(steps, request.Texts), step => gateway.SendStepAsync(session, step, cancellationToken)).ConfigureAwait(false);
    }

    private static async Task<string> ExportAsync(AppRecording recording, RecordRequest request, CancellationToken cancellationToken)
    {
        var path = request.Path is { Length: > 0 } given ? given : throw new ServerException("InvalidArgument", "action=export needs path=", "pass path=<file>.json, or format=xunit path=<file>.cs");
        var flow = Filled(recording.Flow());
        var content = request.Format?.ToUpperInvariant() switch
        {
            null or "" or "JSON" => RecordingFile.Write(flow),
            "XUNIT" => FlaUiTest.Render(FlaUiTest.ClassName(flow.App), flow.Executable ?? throw NoExecutable(), flow.Steps),
            _ => throw Invalid("format", request.Format, "json or xunit"),
        };

        return recording.Header() + "\nsaved " + await RecordingFile.SaveAsync(path, content, cancellationToken).ConfigureAwait(false);
    }

    private static AppRecording Recorded(AgentGateway gateway, string? app) =>
        gateway.Recordings.Only(app) ?? gateway.Recordings.OfProcess(gateway.Sessions.ProcessIdOf(app)) ?? throw NothingRecorded();

    private static RecordedFlow Filled(RecordedFlow flow) => flow.Steps.Count > 0 ? flow : throw NothingRecorded();

    private static string? ExecutableOf(int processId)
    {
        if (!Process.TryGetProcessById(processId, out var process))
            return null;

        using (process)
        {
            try
            {
                return process.MainModule?.FileName is { } path && !Path.GetFileName(path).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase) ? path : null;
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
            {
                return null;
            }
        }
    }

    private static ServerException NothingRecorded() =>
        new("NothingRecorded", "no steps are recorded for this app", "call record action=start, operate the app, then retry");

    private static ServerException NoExecutable() =>
        new("NoExecutable", "the recorded app has no exe a test could launch: it runs under dotnet.exe or its path could not be read", "start the app from its own exe with launch path=<exe> and record again, or export format=json");

    private static ServerException Invalid(string name, string? value, string expected) =>
        new("InvalidArgument", "'" + value + "' is not a valid " + name, "pass " + name + "=" + expected);
}
