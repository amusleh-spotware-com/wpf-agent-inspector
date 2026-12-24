using WpfAgentInspector.Agent.Commands;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Agent.Hosting;

internal delegate Task<CommandResult> CommandHandler(CommandArguments arguments, CancellationToken cancellationToken);

internal sealed class CommandRouter
{
    private readonly Dictionary<string, CommandHandler> handlers = [with(StringComparer.Ordinal)];

    public IReadOnlyCollection<string> Names => handlers.Keys;

    public static CommandRouter Create()
    {
        var router = new CommandRouter();

        SessionCommands.Register(router);
        TreeCommands.Register(router);
        PropertyCommands.Register(router);
        StyleCommands.Register(router);
        ForceStateCommands.Register(router);
        MethodCommands.Register(router);
        EventCommands.Register(router);
        VisualCommands.Register(router);
        InputCommands.Register(router);
        WaitCommands.Register(router);
        LogCommands.Register(router);
        AuditCommands.Register(router);
        DataContextCommands.Register(router);
        ResourceCommands.Register(router);
        CheckCommands.Register(router);

        return router;
    }

    public void Add(string name, CommandHandler handler) => handlers[name] = handler;

    public async Task<AgentReply> DispatchAsync(AgentRequest request, CancellationToken cancellationToken)
    {
        if (!handlers.TryGetValue(request.Command, out var handler))
            return Failed(request.Id, AgentErrors.UnknownCommand(request.Command, handlers.Keys));

        try
        {
            var result = await handler(new CommandArguments(request.Arguments), cancellationToken).ConfigureAwait(false);

            return new AgentReply(request.Id, true, result.Text, result.Binary);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return Failed(request.Id, AgentErrors.From(exception));
        }
    }

    private static AgentReply Failed(uint id, AgentException error) => new(id, false, error.Render(), null);
}
