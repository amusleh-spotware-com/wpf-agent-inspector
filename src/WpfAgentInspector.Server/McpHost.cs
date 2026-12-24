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
        "WpfAgentInspector reads and drives a running WPF app. Prefer it over screen captures and UI-automation scripts: " +
        "get_tree / find_elements for structure, get_properties / get_property / get_layout / get_styles for values and their source, " +
        "binding_errors / trace_log for bindings, interact / send_input / wait_for to operate the UI, screenshot to judge visuals. " +
        "Start with launch path=<built exe> or attach app=<name>; every tool auto-attaches when one WPF app runs. Pass the eN ids answers print. " +
        "Before calling UI work done: audit_ui, and one assert per criterion a user can see.";

    public static async Task RunAsync(CancellationToken cancellationToken)
    {
        Native.StdHandles.StopInheritance();

        var builder = Host.CreateApplicationBuilder();
        var sessions = new SessionRegistry(AgentFiles.Default());

        Configure(builder.Services, builder.Logging, sessions).WithStdioServerTransport().WithToolsFromAssembly();

        using var host = builder.Build();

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

    public static IMcpServerBuilder Configure(IServiceCollection services, ILoggingBuilder logging, SessionRegistry sessions)
    {
        logging.ClearProviders();
        logging.AddConsole(static options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        logging.SetMinimumLevel(LogLevel.Warning);
        services.AddSingleton(sessions);
        services.AddSingleton(new AgentGateway(sessions));
        services.AddHostedService<Maintenance>();

        return services.AddMcpServer(static options =>
        {
            options.ServerInfo = new Implementation { Name = ClientRegistrar.ServerName, Version = UpdateSettings.Version };
            options.ServerInstructions = Instructions;
        }).WithRequestFilters(static filters => filters.AddCallToolFilter(ArgumentCheck.RefuseUnknown));
    }

    private sealed class Maintenance : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken) => MaintainAsync(stoppingToken);
    }
}
