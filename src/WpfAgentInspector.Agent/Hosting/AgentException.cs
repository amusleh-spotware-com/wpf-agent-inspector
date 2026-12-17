namespace WpfAgentInspector.Agent.Hosting;

internal sealed class AgentException(string code, string message, string remedy) : Exception(message)
{
    public string Code { get; } = code;

    public string Remedy { get; } = remedy;

    public string Render() => "ERROR " + Code + ": " + Message + "\nremedy: " + Remedy;
}
