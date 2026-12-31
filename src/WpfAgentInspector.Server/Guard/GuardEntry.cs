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
        catch (Exception exception) when (exception is System.Text.Json.JsonException or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return 0;
        }
    }

    public static async Task<GuardVerdict> DecideAsync(GuardHook hook, HookPayload payload, CancellationToken cancellationToken)
    {
        if (hook is GuardHook.PostToolUse)
            return await SessionReminder.DecideAsync(payload, SessionMemory.Named(payload.SessionId), cancellationToken).ConfigureAwait(false);

        if (hook is GuardHook.PreToolUse && !GuardPolicy.IsReplaced(payload))
            return GuardVerdict.Allowed;

        var wpf = await WpfWorkspace.ContainsWpfAsync(payload.WorkingDirectory, cancellationToken).ConfigureAwait(false);

        return hook is GuardHook.PreToolUse ? GuardPolicy.PreToolUse(payload, wpf) : GuardPolicy.SessionStart(wpf);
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
