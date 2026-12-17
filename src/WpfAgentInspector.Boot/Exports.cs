using System.Runtime.InteropServices;

namespace WpfAgentInspector.Boot;

public static class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "WpfAgentInspectorBoot")]
    public static uint Boot(nint argument)
    {
        var text = Marshal.PtrToStringUni(argument) ?? string.Empty;
        var request = BootRequest.Parse(text);

        try
        {
            return request is null ? BootCodes.BadRequest : Bootstrapper.Run(request);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            BootLog.Write(request?.Log, "unexpected: " + exception);

            return BootCodes.Unexpected;
        }
    }
}
