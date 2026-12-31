using System.CommandLine;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Guard;
using WpfAgentInspector.Server.Install;
using WpfAgentInspector.Server.Remote;

CommandLine.UseUtf8WhenRedirected();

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
            RemoteCommands.Guest(),
            RemoteCommands.Bundle(),
        };
        var invocation = arguments is [] || (arguments[0].StartsWith('-') && !RootOptions.Contains(arguments[0], StringComparer.Ordinal)) ? ["serve", .. arguments] : arguments;

        return await root.Parse(invocation).InvokeAsync().ConfigureAwait(false);
    }

    private static Command Serve()
    {
        var http = new Option<string?>("--http") { Description = "Serve MCP over HTTP at this address instead of stdio, e.g. http://0.0.0.0:5590 - for driving apps in a VM or on another machine from the host. Requires a bearer token." };
        var token = RemoteCommands.TokenOption();
        var tokenFile = new Option<string?>("--token-file") { Description = "Read the bearer token from this file; one is created there when it does not exist." };
        var serve = new Command("serve", "Run the MCP server over stdio, or over HTTP with --http.") { http, token, tokenFile };

        serve.SetAction(async (result, cancellationToken) =>
        {
            if (result.GetValue(http) is not { Length: > 0 } url)
            {
                await McpHost.RunAsync(cancellationToken).ConfigureAwait(false);

                return;
            }

            await RemoteHost.RunAsync(url, await RemoteToken.ResolveAsync(result.GetValue(token), result.GetValue(tokenFile), cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        });

        return serve;
    }

    private static Command Install()
    {
        var client = new Option<string?>("--client") { Description = "claude-code, cursor, vscode or windsurf. Omit to register with every client found." };
        var skill = new Option<bool>("--skill") { Description = "Also install the agent skill that teaches which WpfAgentInspector tool answers which question." };
        var guard = new Option<bool>("--guard") { Description = "Also install Claude Code hooks that advise: a reminder to check a XAML edit in the live app, sent on the first build after it, one a session after a screen capture or a UI script, and an announcement at session start. Nothing is denied, and the denying hook of an older version is removed." };
        var strict = new Option<bool>("--guard-strict") { Description = "As --guard, and also deny shell commands that capture the screen or drive a UI by script in WPF workspaces. Tools of other MCP servers are never denied." };
        var remote = RemoteCommands.RemoteOption();
        var token = RemoteCommands.TokenOption();
        var tokenFile = new Option<string?>("--token-file") { Description = "Read the remote server's bearer token from this file instead of --token, so it stays out of your shell history." };
        var name = RemoteCommands.NameOption();
        var install = new Command("install", "Register WpfAgentInspector with your MCP clients - the local server, or with --remote one running in a VM.") { client, skill, guard, strict, remote, token, tokenFile, name };

        install.SetAction(async (result, cancellationToken) =>
        {
            var url = result.GetValue(remote);
            var secret = result.GetValue(tokenFile) is { Length: > 0 } file ? (await File.ReadAllTextAsync(file, cancellationToken).ConfigureAwait(false)).Trim() : result.GetValue(token);
            var target = new RegistrationTarget(result.GetValue(name) ?? (url is null ? ClientRegistrar.ServerName : RemoteCommands.RemoteName), url, secret);

            var answer = await ClientRegistrar.RegisterAsync(result.GetValue(client), target, Tools(), cancellationToken).ConfigureAwait(false);

            Console.WriteLine(answer.Text);

            if (result.GetValue(skill))
                Console.WriteLine(await ClientRegistrar.InstallSkillAsync(cancellationToken).ConfigureAwait(false));

            if (result.GetValue(guard) || result.GetValue(strict))
                Console.WriteLine(await ClientRegistrar.InstallGuardAsync(result.GetValue(strict), cancellationToken).ConfigureAwait(false));

            return answer.ExitCode;
        });

        return install;
    }

    private static InstallTools Tools() => InstallTools.FromPath(Environment.GetEnvironmentVariable("PATH"));

    private static Command Uninstall()
    {
        var client = new Option<string?>("--client") { Description = "Only this client." };
        var name = RemoteCommands.NameOption();
        var uninstall = new Command("uninstall", "Remove WpfAgentInspector from your MCP clients and remove its hooks.") { client, name };

        uninstall.SetAction(async (result, cancellationToken) =>
        {
            var answer = await ClientRegistrar.UnregisterAsync(result.GetValue(client), result.GetValue(name) ?? ClientRegistrar.ServerName, Tools(), cancellationToken).ConfigureAwait(false);

            Console.WriteLine(answer.Text);

            return answer.ExitCode;
        });

        return uninstall;
    }

    private static Command Doctor()
    {
        var url = RemoteCommands.RemoteOption();
        var token = RemoteCommands.TokenOption();
        var doctor = new Command("doctor", "Check the payload, client registrations, skill, hooks and the WPF apps WpfAgentInspector can see; with --remote and --token, also check that a VM's server answers and list the apps it sees.") { url, token };

        doctor.SetAction(async (result, cancellationToken) =>
        {
            Console.WriteLine(await WpfAgentInspector.Server.Install.Doctor.RunAsync(cancellationToken).ConfigureAwait(false));

            if (result.GetValue(url) is not { Length: > 0 } remote)
                return 0;

            Console.WriteLine("remote " + remote + ":");

            return await ToolCall.RunAsync(new ToolCall.ToolRequest("list_apps", null, remote, result.GetValue(token)), Console.Out, cancellationToken).ConfigureAwait(false);
        });

        return doctor;
    }

    private static Command Guard()
    {
        var post = new Option<bool>("--post") { Description = "Read a PostToolUse payload." };
        var session = new Option<bool>("--session") { Description = "Read a SessionStart payload." };
        var strict = new Option<bool>("--strict") { Description = "Read a PreToolUse payload and deny screen-capture commands; the default without --post or --session." };
        var guard = new Command("guard", "Claude Code hook entry point: reads a hook payload on stdin.") { post, session, strict };

        guard.SetAction((result, cancellationToken) =>
            GuardEntry.RunAsync(result.GetValue(post) ? GuardHook.PostToolUse : result.GetValue(session) ? GuardHook.SessionStart : GuardHook.PreToolUse, Console.In, Console.Out, cancellationToken));

        return guard;
    }

    private static Command Call()
    {
        var tool = new Argument<string>("tool") { Description = "MCP tool name, e.g. get_tree." };
        var json = new Option<string?>("--json") { Description = "Tool arguments as a JSON object." };
        var url = new Option<string?>("--url") { Description = "Call a remote WpfAgentInspector served with serve --http, e.g. http://172.31.252.65:5590/mcp, instead of this binary." };
        var token = RemoteCommands.TokenOption();
        var save = new Option<string?>("--save") { Description = "Write an image the tool answers (screenshot) to this file on this machine - with --url the PNG comes back from the remote server." };
        var call = new Command("call", "Call one tool of this binary, or of a remote server with --url, from the shell and print its answer.") { tool, json, url, token, save };

        call.SetAction((result, cancellationToken) =>
            ToolCall.RunAsync(new ToolCall.ToolRequest(result.GetValue(tool)!, result.GetValue(json), result.GetValue(url), result.GetValue(token), result.GetValue(save)), Console.Out, cancellationToken));

        return call;
    }

    public static void UseUtf8WhenRedirected()
    {
        var utf8 = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        if (Console.IsOutputRedirected)
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true });

        if (Console.IsErrorRedirected)
            Console.SetError(new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true });

        if (Console.IsInputRedirected)
            Console.SetIn(new StreamReader(Console.OpenStandardInput(), utf8));
    }
}
