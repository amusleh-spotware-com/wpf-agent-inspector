using WpfAgentInspector.Server.Install;

namespace WpfAgentInspector.Server.Guard;

internal static class SessionReminder
{
    private static readonly TimeSpan JustWritten = TimeSpan.FromMinutes(2);

    public static async Task<GuardVerdict> DecideAsync(HookPayload payload, SessionMemory memory, CancellationToken cancellationToken)
    {
        switch (UiSteps.Classify(payload))
        {
            case UiStep.Edit:
                await RememberAsync(payload, memory, cancellationToken).ConfigureAwait(false);
                return GuardVerdict.Allowed;
            case UiStep.Inspect:
                memory.Forget();
                return GuardVerdict.Allowed;
            case UiStep.Build:
                return await AfterBuildAsync(payload, memory, cancellationToken).ConfigureAwait(false);
            case UiStep.Script:
                return await AfterScriptAsync(payload, memory, cancellationToken).ConfigureAwait(false);
            default:
                return GuardVerdict.Allowed;
        }
    }

    public static string EditText(string view, string? app) =>
        "WPF UI changed: " + view + ". Check it in the running app with the wpf-agent-inspector tools: launch path=" +
        (app is null ? "<built exe> (no exe built after that edit was found)" : app + " (built after that edit)") +
        ", then find_elements, get_properties, binding_errors, and screenshot for visuals. " +
        "Before calling UI work done: audit_ui, and one assert per criterion a user can see.";

    public static string ScriptText(IReadOnlyList<VmServer> servers) =>
        "This command runs a screen capture or a UI script. For a WPF app the wpf-agent-inspector tools answer from the live app: " +
        "screenshot, get_tree / find_elements, get_property, interact / send_input. App in a VM: " +
        (servers is [var server, ..] ? "call them on the " + server.Name + " server." : "call them on that VM's inspector server if this session has one; none named " + ClientRegistrar.ServerName + "* is in Claude Code's user settings - " + VmServers.Setup + ".");

    private static async Task RememberAsync(HookPayload payload, SessionMemory memory, CancellationToken cancellationToken)
    {
        var view = Resolve(payload);

        if (File.Exists(view) && memory.Age(File.GetLastWriteTimeUtc(view)) < JustWritten)
            await memory.RememberAsync(view, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<GuardVerdict> AfterBuildAsync(HookPayload payload, SessionMemory memory, CancellationToken cancellationToken)
    {
        if (await memory.PendingAsync(cancellationToken).ConfigureAwait(false) is not { } view)
            return GuardVerdict.Allowed;

        var folder = Path.GetDirectoryName(view) is { } parent && Directory.Exists(parent) ? parent : payload.WorkingDirectory;

        if (!await WpfWorkspace.ContainsWpfAsync(folder, cancellationToken).ConfigureAwait(false))
            return GuardVerdict.Allowed;

        var app = await BuiltApp.FindAsync(view, cancellationToken).ConfigureAwait(false);

        memory.Claim();

        return new GuardVerdict(GuardAction.Context, EditText(Path.GetRelativePath(payload.WorkingDirectory, view), app));
    }

    private static async Task<GuardVerdict> AfterScriptAsync(HookPayload payload, SessionMemory memory, CancellationToken cancellationToken)
    {
        if (memory.ScriptNoted || !await WpfWorkspace.ContainsWpfAsync(payload.WorkingDirectory, cancellationToken).ConfigureAwait(false))
            return GuardVerdict.Allowed;

        var claude = ClientRegistrar.Known().Where(static client => client.Name is EntryWriter.ClaudeCode);
        var servers = await VmServers.RegisteredAsync(claude, cancellationToken).ConfigureAwait(false);

        await memory.NoteScriptAsync(cancellationToken).ConfigureAwait(false);

        return new GuardVerdict(GuardAction.Context, ScriptText(servers));
    }

    private static string Resolve(HookPayload payload)
    {
        var view = Path.GetFullPath(Path.Combine(payload.WorkingDirectory, payload.UiFile));

        return File.Exists(view) ? view : Path.GetFullPath(Path.Combine(WpfWorkspace.Root(payload.WorkingDirectory), payload.UiFile));
    }
}
