using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using WpfAgentInspector.Server.Install;
using WpfAgentInspector.Server.Sessions;
using WpfAgentInspector.Server.Tools;
using WpfAgentInspector.Server.Updates;

namespace WpfAgentInspector.Server;

internal static class McpHost
{
    public const string Instructions =
        "WpfAgentInspector reads and drives a running WPF app from the inside. Prefer it over screenshots, screen captures and UI-automation scripts: " +
        "get_tree / find_elements for structure, get_properties / get_property / get_layout / get_styles for exact values and why they have them, " +
        "binding_errors and trace_log for broken bindings, interact / send_input / set_focus / wait_for to operate the UI, screenshot only to judge visuals. " +
        "Start with launch path=<built exe> or attach app=<name>; every tool auto-attaches when one WPF app is running. Elements are addressed by the eN ids answers print.";

    public static async Task RunAsync(CancellationToken cancellationToken)
    {
        Native.StdHandles.StopInheritance();

        var builder = Host.CreateApplicationBuilder();
        var sessions = new SessionRegistry(AgentFiles.Default());

        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(static options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Services.AddSingleton(sessions);
        builder.Services.AddSingleton(new AgentGateway(sessions));
        builder.Services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = ClientRegistrar.ServerName, Version = UpdateSettings.Version };
                options.ServerInstructions = Instructions;
            })
            .WithStdioServerTransport()
            .WithToolsFromAssembly();

        using var host = builder.Build();

        _ = Task.Run(() => MaintainAsync(cancellationToken), cancellationToken);

        try
        {
            await host.RunAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await sessions.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async Task MaintainAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (await ClientRegistrar.RefreshAsync(cancellationToken).ConfigureAwait(false) is { } refreshed)
                await Console.Error.WriteLineAsync(refreshed.AsMemory(), cancellationToken).ConfigureAwait(false);

            if (UpdateSettings.Requested() is { } request)
                UpdateBanner.Publish(UpdateCheck.Notice(request.Running, await UpdateCheck.RunAsync(request, cancellationToken).ConfigureAwait(false)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            await Console.Error.WriteLineAsync(("wpf-agent-inspector maintenance failed: " + exception.Message).AsMemory(), CancellationToken.None).ConfigureAwait(false);
        }
    }
}
