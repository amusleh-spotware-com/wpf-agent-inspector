namespace WpfAgentInspector.Agent.Hosting;

internal readonly record struct CommandResult(string Text, byte[]? Binary)
{
    public static CommandResult Of(string text) => new(text, null);

    public static Task<CommandResult> Done(string text) => Task.FromResult(new CommandResult(text, null));
}
