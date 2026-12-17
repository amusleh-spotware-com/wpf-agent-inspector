namespace WpfAgentInspector.Boot;

internal static class Bootstrapper
{
    public static uint Run(BootRequest request) =>
        request.IsFramework ? FrameworkHost.Run(request) : CoreHost.Run(request);
}
