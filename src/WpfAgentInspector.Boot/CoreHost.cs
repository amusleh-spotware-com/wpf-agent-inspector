namespace WpfAgentInspector.Boot;

internal static unsafe class CoreHost
{
    private const int LoadAssemblyAndGetFunctionPointer = 5;
    private static readonly nint UnmanagedCallersOnlyMethod = -1;

    public static uint Run(BootRequest request)
    {
        var hostfxr = Native.GetModuleHandle("hostfxr.dll");

        if (hostfxr == 0)
            return BootLog.Fail(request, BootCodes.NoHostFxr, 0);

        var initialize = Native.GetProcAddress(hostfxr, "hostfxr_initialize_for_runtime_config");
        var runtimeDelegate = Native.GetProcAddress(hostfxr, "hostfxr_get_runtime_delegate");
        var close = Native.GetProcAddress(hostfxr, "hostfxr_close");

        return initialize == 0 || runtimeDelegate == 0 || close == 0
            ? BootLog.Fail(request, BootCodes.HostFxrExports, 0)
            : Join(request, initialize, runtimeDelegate, close);
    }

    private static uint Join(BootRequest request, nint initialize, nint runtimeDelegate, nint close)
    {
        nint context = 0;
        int status;

        fixed (char* config = request.Config)
            status = ((delegate* unmanaged<char*, nint, nint*, int>)initialize)(config, 0, &context);

        if (status < 0 || context == 0)
            return BootLog.Fail(request, BootCodes.InitializeRuntime, status);

        nint loader = 0;

        status = ((delegate* unmanaged<nint, int, nint*, int>)runtimeDelegate)(context, LoadAssemblyAndGetFunctionPointer, &loader);
        ((delegate* unmanaged<nint, int>)close)(context);

        return status < 0 || loader == 0 ? BootLog.Fail(request, BootCodes.RuntimeDelegate, status) : Load(request, loader);
    }

    private static uint Load(BootRequest request, nint loader)
    {
        nint entry = 0;
        int status;

        fixed (char* agent = request.Agent)
        fixed (char* type = request.Type)
        fixed (char* method = request.Method)
            status = ((delegate* unmanaged<char*, char*, char*, nint, nint, nint*, int>)loader)(agent, type, method, UnmanagedCallersOnlyMethod, 0, &entry);

        if (status < 0 || entry == 0)
            return BootLog.Fail(request, BootCodes.LoadAssembly, status);

        fixed (char* argument = request.Argument)
            return (uint)((delegate* unmanaged<char*, int, int>)entry)(argument, request.Argument.Length * sizeof(char));
    }
}
