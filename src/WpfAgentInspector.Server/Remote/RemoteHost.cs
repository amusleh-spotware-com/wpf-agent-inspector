using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.Server.Remote;

internal static class RemoteHost
{
    public const string Path = "/mcp";

    public static async Task RunAsync(string url, string token, CancellationToken cancellationToken)
    {
        Native.StdHandles.StopInheritance();

        var sessions = new SessionRegistry(AgentFiles.Default());

        try
        {
            await using var app = Build(url, token, sessions);

            await Console.Error.WriteLineAsync(("wpf-agent-inspector serving MCP over HTTP at " + url.TrimEnd('/') + Path + " - every request needs the bearer token").AsMemory(), cancellationToken).ConfigureAwait(false);
            await app.RunAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await sessions.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static Task Authorize(HttpContext context, RequestDelegate next, string token)
    {
        if (RemoteToken.Matches(context.Request.Headers.Authorization, token))
            return next(context);

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;

        return Task.CompletedTask;
    }

    private static WebApplication Build(string url, string token, SessionRegistry sessions)
    {
        var builder = WebApplication.CreateSlimBuilder();

        builder.WebHost.UseUrls(url);
        McpHost.Configure(builder.Services, builder.Logging, sessions).WithHttpTransport().WithToolsFromAssembly(typeof(RemoteHost).Assembly);

        var app = builder.Build();

        app.Use((context, next) => Authorize(context, next, token));
        app.MapMcp(Path);

        return app;
    }
}
