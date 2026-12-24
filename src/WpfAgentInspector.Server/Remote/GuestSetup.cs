using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace WpfAgentInspector.Server.Remote;

internal sealed record GuestRequest(int Port, bool Remove, bool DryRun, string RunLevel = "HIGHEST");

internal static class GuestSetup
{
    private static readonly TimeSpan StepDeadline = TimeSpan.FromSeconds(30);

    public static async Task<string> RunAsync(GuestRequest request, CancellationToken cancellationToken)
    {
        var tokenFile = RemoteToken.DefaultFile();
        var tooLong = request.Remove ? null : GuestSteps.TooLong(GuestSteps.ServeCommand(GuestSteps.LogonTask(request.Port, tokenFile, request.RunLevel)));

        if (tooLong is not null && !request.DryRun)
            return "ERROR " + tooLong;

        var tokenWrittenBeforeTheTaskStarts = request.Remove ? null : await RemoteToken.ResolveAsync(null, tokenFile, cancellationToken).ConfigureAwait(false);
        var warning = tooLong is null ? [] : (string[])["warning: " + tooLong];
        var steps = await StepsAsync(request, tokenFile, cancellationToken).ConfigureAwait(false);

        return string.Join('\n', warning.Concat(steps).Concat(tokenWrittenBeforeTheTaskStarts is null ? [] : HostCommands(request.Port, tokenWrittenBeforeTheTaskStarts)));
    }

    private static IEnumerable<string> HostCommands(int port, string token) =>
        HostNames().Select(address => "on the host: wpf-agent-inspector install --remote http://" + address + ":" + port.ToString(CultureInfo.InvariantCulture) + RemoteHost.Path + " --token " + token + " --name wpf-agent-inspector-vm");

    private static IEnumerable<string> HostNames() => [Environment.MachineName.ToLowerInvariant() + ".mshome.net", .. Addresses()];

    private static IEnumerable<string> Addresses() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(static adapter => adapter.OperationalStatus is OperationalStatus.Up && adapter.NetworkInterfaceType is not NetworkInterfaceType.Loopback)
            .SelectMany(static adapter => adapter.GetIPProperties().UnicastAddresses)
            .Where(static unicast => unicast.Address.AddressFamily is AddressFamily.InterNetwork && !unicast.Address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
            .Select(static unicast => unicast.Address.ToString());

    private static async Task<string> RunAsync(GuestStep step, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(step.Program) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };

        foreach (var argument in step.Arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start) ?? throw new InvalidOperationException(step.Program + " did not start");
        var output = await process.StandardOutput.ReadToEndAsync(cancellationToken).WaitAsync(StepDeadline, cancellationToken).ConfigureAwait(false);

        await process.WaitForExitAsync(cancellationToken).WaitAsync(StepDeadline, cancellationToken).ConfigureAwait(false);

        return process.ExitCode is 0 || step.MayFail
            ? "ran: " + GuestSteps.Render(step)
            : throw new InvalidOperationException(GuestSteps.Render(step) + " failed with exit code " + process.ExitCode.ToString(CultureInfo.InvariantCulture) + ": " + output.Trim() + " - run it from an elevated prompt");
    }

    private static async Task<IReadOnlyList<string>> StepsAsync(GuestRequest request, string tokenFile, CancellationToken cancellationToken)
    {
        if (request.Remove)
            return request.DryRun ? Planned(GuestSteps.Remove()) : await RunAllAsync(GuestSteps.Remove(), cancellationToken).ConfigureAwait(false);

        var definition = GuestSteps.DefinitionFile(tokenFile);
        var task = GuestSteps.LogonTask(request.Port, tokenFile, request.RunLevel);
        var steps = GuestSteps.Install(request.Port, definition);

        return request.DryRun
            ? [.. Planned(steps), "planned " + definition + ":", GuestTaskXml.Render(task)]
            : await RegisterAsync(steps, definition, task, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<string>> RegisterAsync(IReadOnlyList<GuestStep> steps, string definition, GuestTask task, CancellationToken cancellationToken)
    {
        await GuestTaskXml.WriteAsync(definition, task, cancellationToken).ConfigureAwait(false);

        try
        {
            return await RunAllAsync(steps, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            File.Delete(definition);
        }
    }

    private static List<string> Planned(IReadOnlyList<GuestStep> steps) => [.. steps.Select(static step => "planned: " + GuestSteps.Render(step))];

    private static async Task<IReadOnlyList<string>> RunAllAsync(IReadOnlyList<GuestStep> steps, CancellationToken cancellationToken)
    {
        var lines = new List<string>();

        foreach (var step in steps)
            lines.Add(await RunAsync(step, cancellationToken).ConfigureAwait(false));

        return lines;
    }
}
