using System.Text.Json.Nodes;

namespace WpfAgentInspector.Server.Guard;

internal enum GuardHook
{
    PreToolUse,
    PostToolUse,
    SessionStart,
}

internal static class GuardEntry
{
    private static readonly TimeSpan NudgeInterval = TimeSpan.FromMinutes(10);

    public static GuardHook? Route(ReadOnlySpan<string> arguments) => arguments switch
    {
        ["guard"] or ["guard", "--strict"] => GuardHook.PreToolUse,
        ["guard", "--post"] => GuardHook.PostToolUse,
        ["guard", "--session"] => GuardHook.SessionStart,
        _ => null,
    };

    public static async Task<int> RunAsync(GuardHook hook, TextReader input, TextWriter output, CancellationToken cancellationToken)
    {
        try
        {
            var payload = HookPayload.Parse(await input.ReadToEndAsync(cancellationToken).ConfigureAwait(false));
            var verdict = await DecideAsync(hook, payload, cancellationToken).ConfigureAwait(false);

            if (Render(hook, verdict) is { } json)
                await output.WriteLineAsync(json.AsMemory(), cancellationToken).ConfigureAwait(false);

            return 0;
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    public static async Task<GuardVerdict> DecideAsync(GuardHook hook, HookPayload payload, CancellationToken cancellationToken)
    {
        var candidate = hook switch
        {
            GuardHook.PreToolUse => GuardPolicy.IsReplaced(payload),
            GuardHook.PostToolUse => GuardPolicy.ChangesUi(payload) && Throttle.Due(payload.SessionId, NudgeInterval),
            _ => true,
        };

        if (!candidate)
            return GuardVerdict.Allowed;

        var wpf = await WpfWorkspace.ContainsWpfAsync(payload.WorkingDirectory, cancellationToken).ConfigureAwait(false);

        return hook switch
        {
            GuardHook.PreToolUse => GuardPolicy.PreToolUse(payload, wpf),
            GuardHook.PostToolUse => GuardPolicy.PostToolUse(payload, wpf),
            _ => GuardPolicy.SessionStart(wpf),
        };
    }

    public static string? Render(GuardHook hook, GuardVerdict verdict) => verdict.Action switch
    {
        GuardAction.Deny => new JsonObject
        {
            ["hookSpecificOutput"] = new JsonObject
            {
                ["hookEventName"] = "PreToolUse",
                ["permissionDecision"] = "deny",
                ["permissionDecisionReason"] = verdict.Text,
            },
        }.ToJsonString(),
        GuardAction.Context => new JsonObject
        {
            ["hookSpecificOutput"] = new JsonObject
            {
                ["hookEventName"] = hook is GuardHook.SessionStart ? "SessionStart" : "PostToolUse",
                ["additionalContext"] = verdict.Text,
            },
        }.ToJsonString(),
        _ => null,
    };
}

internal static class Throttle
{
    public static bool Due(string sessionId, TimeSpan interval)
    {
        var marker = Path.Combine(Path.GetTempPath(), "wpf-agent-inspector-hooks", (sessionId.Length > 0 ? Safe(sessionId) : "default") + ".nudge");

        if (File.Exists(marker) && DateTime.UtcNow - File.GetLastWriteTimeUtc(marker) < interval)
            return false;

        Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        File.Create(marker).Dispose();
        File.SetLastWriteTimeUtc(marker, DateTime.UtcNow);

        return true;
    }

    private static string Safe(string text) => string.Concat(text.Where(static character => char.IsAsciiLetterOrDigit(character) || character is '-'));
}
