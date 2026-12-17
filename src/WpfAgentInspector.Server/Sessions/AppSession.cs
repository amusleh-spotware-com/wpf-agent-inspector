namespace WpfAgentInspector.Server.Sessions;

internal sealed record AppSession(int ProcessId, string Name, AgentClient Client, string Hello, string Mode)
{
    public string Label => ProcessId.ToString(CultureInfo.InvariantCulture) + " " + Name;
}
