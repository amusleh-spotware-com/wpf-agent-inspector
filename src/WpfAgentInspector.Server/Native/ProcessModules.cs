using Microsoft.Win32.SafeHandles;

namespace WpfAgentInspector.Server.Native;

internal sealed record ModuleInfo(string Path, nint Base)
{
    public bool Named(string fileName) => System.IO.Path.GetFileName(Path.AsSpan()).Equals(fileName, StringComparison.OrdinalIgnoreCase);
}

internal static unsafe class ProcessModules
{
    private const int Capacity = 2048;
    private const int PathCapacity = 1024;

    public static List<ModuleInfo> Read(SafeProcessHandle process)
    {
        var handles = new nint[Capacity];
        uint needed;

        fixed (nint* buffer = handles)
        {
            if (!Win32.EnumProcessModulesEx(process, buffer, (uint)(handles.Length * sizeof(nint)), out needed, Win32.AllModules))
                return [];
        }

        var count = Math.Min(handles.Length, (int)(needed / (uint)sizeof(nint)));
        List<ModuleInfo> modules = [with(count)];

        for (var index = 0; index < count; index++)
        {
            if (PathOf(process, handles[index]) is { } path)
                modules.Add(new ModuleInfo(path, handles[index]));
        }

        return modules;
    }

    private static string? PathOf(SafeProcessHandle process, nint module)
    {
        var buffer = stackalloc char[PathCapacity];
        var length = Win32.GetModuleFileNameEx(process, module, buffer, PathCapacity);

        return length is 0 ? null : new string(buffer, 0, (int)length);
    }
}
