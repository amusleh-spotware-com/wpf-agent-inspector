using System.CommandLine;

namespace WpfAgentInspector.Server.Remote;

internal static class RemoteCommands
{
    public const int DefaultPort = 5590;
    public const string RemoteName = "wpf-agent-inspector-remote";

    public static Command Guest()
    {
        var port = new Option<int>("--port") { Description = "TCP port the guest serves MCP on.", DefaultValueFactory = static _ => DefaultPort };
        var remove = new Option<bool>("--remove") { Description = "Remove the logon task and the firewall rule instead." };
        var dryRun = new Option<bool>("--dry-run") { Description = "Print the steps without running them." };
        var runLevel = new Option<string>("--run-level") { Description = "highest (default: the server can inspect and inject into apps started elevated, which ui-lab's interactive helper does) or limited.", DefaultValueFactory = static _ => "highest" };
        var guest = new Command("guest", "Run once inside a VM: serve MCP over HTTP from the VM's console session at every logon (an interactive scheduled task, so the server sees the desktop and its apps), open the firewall port, create the bearer token, and print the host's install command.") { port, remove, dryRun, runLevel };

        guest.SetAction(async (result, cancellationToken) =>
            Console.WriteLine(await GuestSetup.RunAsync(new GuestRequest(result.GetValue(port), result.GetValue(remove), result.GetValue(dryRun), result.GetValue(runLevel)!), cancellationToken).ConfigureAwait(false)));

        return guest;
    }

    public static Option<string?> RemoteOption() => new("--remote") { Description = "Register a WpfAgentInspector that runs on another machine or VM, by its HTTP endpoint, e.g. http://172.31.252.65:5590/mcp (printed by `guest` in the VM)." };

    public static Option<string?> TokenOption() => new("--token") { Description = "The bearer token the remote server requires." };

    public static Option<string?> NameOption() => new("--name") { Description = "Server name in the MCP client; default wpf-agent-inspector, or wpf-agent-inspector-remote with --remote so the local entry is never replaced." };

    public static Command Bundle()
    {
        var output = new Option<string>("--out") { Description = "Folder to write the bundle to.", Required = true };
        var bundle = new Command("bundle", "Write a folder holding this tool and its own .NET runtime, plus guest.cmd: copy it into a VM and run guest.cmd there - the VM needs no .NET SDK or runtime.") { output };

        bundle.SetAction(async (result, cancellationToken) => Console.WriteLine(await GuestBundle.CreateAsync(result.GetValue(output)!, cancellationToken).ConfigureAwait(false)));

        return bundle;
    }
}
