using System.CommandLine;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Guard;
using WpfAgentInspector.Server.Install;

return GuardEntry.Route(args) is { } hook
    ? await GuardEntry.RunAsync(hook, Console.In, Console.Out, CancellationToken.None).ConfigureAwait(false)
    : await CommandLine.RunAsync(args).ConfigureAwait(false);

internal static class CommandLine
{
    private static readonly string[] RootOptions = ["--version", "--help", "-h", "-?", "/?"];

    public static async Task<int> RunAsync(string[] arguments)
    {
        var root = new RootCommand("WpfAgentInspector - MCP server that gives AI agents live access to the visual tree of a running WPF app.")
        {
            Serve(),
            Install(),
            Uninstall(),
            Doctor(),
            Guard(),
            Call(),
        };
        var invocation = arguments is [] || (arguments[0].StartsWith('-') && !RootOptions.Contains(arguments[0], StringComparer.Ordinal)) ? ["serve", .. arguments] : arguments;

        return await root.Parse(invocation).InvokeAsync().ConfigureAwait(false);
    }

    private static Command Serve()
    {
        var serve = new Command("serve", "Run the MCP server over stdio.");

        serve.SetAction((_, cancellationToken) => McpHost.RunAsync(cancellationToken));

        return serve;
    }

    private static Command Install()
    {
        var client = new Option<string?>("--client") { Description = "claude-code, cursor, vscode or windsurf. Omit to register with every client found." };
        var skill = new Option<bool>("--skill") { Description = "Also install the agent skill that teaches which WpfAgentInspector tool answers which question." };
        var guard = new Option<bool>("--guard") { Description = "Also install Claude Code hooks: deny screen captures and UI-automation scripts in WPF workspaces, remind the agent to verify UI changes with WpfAgentInspector, and announce WpfAgentInspector at session start." };
        var install = new Command("install", "Register WpfAgentInspector with your MCP clients.") { client, skill, guard };

        install.SetAction(async (result, cancellationToken) =>
        {
            Console.WriteLine(await ClientRegistrar.RegisterAsync(result.GetValue(client), cancellationToken).ConfigureAwait(false));

            if (result.GetValue(skill))
                Console.WriteLine(await ClientRegistrar.InstallSkillAsync(cancellationToken).ConfigureAwait(false));

            if (result.GetValue(guard))
                Console.WriteLine(await ClientRegistrar.InstallGuardAsync(cancellationToken).ConfigureAwait(false));
        });

        return install;
    }

    private static Command Uninstall()
    {
        var client = new Option<string?>("--client") { Description = "Only this client." };
        var uninstall = new Command("uninstall", "Remove WpfAgentInspector from your MCP clients and remove its hooks.") { client };

        uninstall.SetAction(async (result, cancellationToken) =>
            Console.WriteLine(await ClientRegistrar.UnregisterAsync(result.GetValue(client), cancellationToken).ConfigureAwait(false)));

        return uninstall;
    }

    private static Command Doctor()
    {
        var doctor = new Command("doctor", "Check the payload, client registrations, skill, hooks and the WPF apps WpfAgentInspector can see.");

        doctor.SetAction(async (_, cancellationToken) => Console.WriteLine(await WpfAgentInspector.Server.Install.Doctor.RunAsync(cancellationToken).ConfigureAwait(false)));

        return doctor;
    }

    private static Command Guard()
    {
        var post = new Option<bool>("--post") { Description = "Read a PostToolUse payload." };
        var session = new Option<bool>("--session") { Description = "Read a SessionStart payload." };
        var guard = new Command("guard", "Claude Code hook entry point: reads a hook payload on stdin.") { post, session };

        guard.SetAction((result, cancellationToken) =>
            GuardEntry.RunAsync(result.GetValue(post) ? GuardHook.PostToolUse : result.GetValue(session) ? GuardHook.SessionStart : GuardHook.PreToolUse, Console.In, Console.Out, cancellationToken));

        return guard;
    }

    private static Command Call()
    {
        var tool = new Argument<string>("tool") { Description = "MCP tool name, e.g. get_tree." };
        var json = new Option<string?>("--json") { Description = "Tool arguments as a JSON object." };
        var call = new Command("call", "Call one tool of this binary from the shell and print its answer.") { tool, json };

        call.SetAction((result, cancellationToken) => ToolCall.RunAsync(result.GetValue(tool)!, result.GetValue(json), Console.Out, cancellationToken));

        return call;
    }
}
