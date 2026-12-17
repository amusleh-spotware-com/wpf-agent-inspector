namespace WpfAgentInspector.Boot;

internal static unsafe class FrameworkHost
{
    private const int QueryInterfaceSlot = 0;
    private const int ReleaseSlot = 2;
    private const int EnumerateLoadedRuntimesSlot = 6;
    private const int NextSlot = 3;
    private const int GetVersionStringSlot = 3;
    private const int GetInterfaceSlot = 9;
    private const int ExecuteInDefaultAppDomainSlot = 11;
    private const int VersionCapacity = 64;

    private static readonly Guid ClrMetaHostClass = new("9280188D-0E8E-4867-B30C-7FA83884E8DE");
    private static readonly Guid ClrMetaHostInterface = new("D332DB9E-B9B3-4125-8207-A14884F53216");
    private static readonly Guid ClrRuntimeInfoInterface = new("BD39D1D2-BA2F-486A-89B0-B4B0CB466891");
    private static readonly Guid ClrRuntimeHostClass = new("90F1A06E-7712-4762-86B5-7A5EBA6BDB02");
    private static readonly Guid ClrRuntimeHostInterface = new("90F1A06C-7712-4762-86B5-7A5EBA6BDB02");

    public static uint Run(BootRequest request)
    {
        var mscoree = Native.GetModuleHandle("mscoree.dll");
        var create = mscoree == 0 ? 0 : Native.GetProcAddress(mscoree, "CLRCreateInstance");

        if (create == 0)
            return BootLog.Fail(request, BootCodes.NoClr, 0);

        void* metaHost = null;
        var clsid = ClrMetaHostClass;
        var iid = ClrMetaHostInterface;
        var status = ((delegate* unmanaged[Stdcall]<Guid*, Guid*, void**, int>)create)(&clsid, &iid, &metaHost);

        if (status < 0 || metaHost is null)
            return BootLog.Fail(request, BootCodes.MetaHost, status);

        try
        {
            return FromLoadedRuntimes(request, metaHost);
        }
        finally
        {
            Release(metaHost);
        }
    }

    private static uint FromLoadedRuntimes(BootRequest request, void* metaHost)
    {
        void* enumerator = null;
        var status = ((delegate* unmanaged[Stdcall]<void*, nint, void**, int>)Slot(metaHost, EnumerateLoadedRuntimesSlot))(metaHost, Native.GetCurrentProcess(), &enumerator);

        if (status < 0 || enumerator is null)
            return BootLog.Fail(request, BootCodes.NoFrameworkRuntime, status);

        try
        {
            return Scan(request, enumerator);
        }
        finally
        {
            Release(enumerator);
        }
    }

    private static uint Scan(BootRequest request, void* enumerator)
    {
        for (var unknown = Next(enumerator); unknown != null; unknown = Next(enumerator))
        {
            var info = RuntimeInfo(unknown);

            Release(unknown);

            if (info is null)
                continue;

            try
            {
                if (IsVersion4(info))
                    return Execute(request, info);
            }
            finally
            {
                Release(info);
            }
        }

        return BootLog.Fail(request, BootCodes.NoFrameworkRuntime, 0);
    }

    private static void* Next(void* enumerator)
    {
        void* unknown = null;
        uint fetched = 0;
        var status = ((delegate* unmanaged[Stdcall]<void*, uint, void**, uint*, int>)Slot(enumerator, NextSlot))(enumerator, 1, &unknown, &fetched);

        return status is 0 && fetched is 1 ? unknown : null;
    }

    private static void* RuntimeInfo(void* unknown)
    {
        void* info = null;
        var iid = ClrRuntimeInfoInterface;
        var status = ((delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)Slot(unknown, QueryInterfaceSlot))(unknown, &iid, &info);

        return status < 0 ? null : info;
    }

    private static bool IsVersion4(void* info)
    {
        var buffer = stackalloc char[VersionCapacity];
        var size = (uint)VersionCapacity;
        var status = ((delegate* unmanaged[Stdcall]<void*, char*, uint*, int>)Slot(info, GetVersionStringSlot))(info, buffer, &size);

        return status >= 0 && size > 2 && buffer[0] == 'v' && buffer[1] == '4';
    }

    private static uint Execute(BootRequest request, void* info)
    {
        void* host = null;
        var clsid = ClrRuntimeHostClass;
        var iid = ClrRuntimeHostInterface;
        var status = ((delegate* unmanaged[Stdcall]<void*, Guid*, Guid*, void**, int>)Slot(info, GetInterfaceSlot))(info, &clsid, &iid, &host);

        if (status < 0 || host is null)
            return BootLog.Fail(request, BootCodes.RuntimeHost, status);

        try
        {
            return ExecuteInDefaultAppDomain(request, host);
        }
        finally
        {
            Release(host);
        }
    }

    private static uint ExecuteInDefaultAppDomain(BootRequest request, void* host)
    {
        uint result = 0;
        int status;

        fixed (char* agent = request.Agent)
        fixed (char* type = request.Type)
        fixed (char* method = request.Method)
        fixed (char* argument = request.Argument)
            status = ((delegate* unmanaged[Stdcall]<void*, char*, char*, char*, char*, uint*, int>)Slot(host, ExecuteInDefaultAppDomainSlot))(host, agent, type, method, argument, &result);

        return status < 0 ? BootLog.Fail(request, BootCodes.Execute, status) : result;
    }

    private static nint Slot(void* instance, int slot) => (*(nint**)instance)[slot];

    private static void Release(void* instance) => ((delegate* unmanaged[Stdcall]<void*, uint>)Slot(instance, ReleaseSlot))(instance);
}
