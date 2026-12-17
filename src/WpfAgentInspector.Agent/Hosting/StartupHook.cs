#if NET
using System.Diagnostics.CodeAnalysis;

[SuppressMessage("Design", "CA1050:Declare types in namespaces", Justification = "DOTNET_STARTUP_HOOKS requires a type named StartupHook in the global namespace.")]
internal static class StartupHook
{
    public static void Initialize()
    {
        try
        {
            WpfAgentInspector.Agent.Hosting.AgentRuntime.Start("startup-hook");
        }
        catch (System.Exception exception) when (exception is not System.OutOfMemoryException)
        {
            System.Diagnostics.Trace.WriteLine("WpfAgentInspector agent did not start: " + exception.Message);
        }
    }
}
#endif
