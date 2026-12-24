using System.IO.Pipelines;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.Server;

internal sealed class InProcessServer : IAsyncDisposable
{
    private static readonly TimeSpan ExitGrace = TimeSpan.FromSeconds(10);
    private static readonly PipeOptions Unbounded = new(pauseWriterThreshold: 0);

    private readonly Pipe requests = new(Unbounded);
    private readonly Pipe answers = new(Unbounded);
    private readonly SessionRegistry sessions = new(AgentFiles.Default());
    private readonly ServiceProvider services;
    private readonly StreamServerTransport transport;
    private readonly McpServer server;
    private readonly Task running;

    public InProcessServer()
    {
        services = Services(sessions);

        var logs = services.GetRequiredService<ILoggerFactory>();

        transport = new StreamServerTransport(requests.Reader.AsStream(), answers.Writer.AsStream(), loggerFactory: logs);
        server = McpServer.Create(transport, services.GetRequiredService<IOptions<McpServerOptions>>().Value, logs, services);
        running = server.RunAsync();
    }

    public StreamClientTransport ClientTransport() => new(requests.Writer.AsStream(), answers.Reader.AsStream());

    public async ValueTask DisposeAsync()
    {
        await requests.Writer.CompleteAsync().ConfigureAwait(false);
        await running.WaitAsync(ExitGrace).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        if (running.IsCompleted)
        {
            await server.DisposeAsync().ConfigureAwait(false);
            await transport.DisposeAsync().ConfigureAwait(false);
            await services.DisposeAsync().ConfigureAwait(false);
        }

        await sessions.DisposeAsync().ConfigureAwait(false);
    }

    private static ServiceProvider Services(SessionRegistry sessions)
    {
        var services = new ServiceCollection();

        services.AddLogging(logging => McpHost.Configure(services, logging, sessions).WithToolsFromAssembly(typeof(InProcessServer).Assembly));

        return services.BuildServiceProvider();
    }
}
