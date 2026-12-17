using System.Runtime.InteropServices;

namespace WpfAgentInspector.Server.Native;

internal sealed record TopWindow(nint Handle, int ProcessId, string ClassName, string Title, bool Visible)
{
    public bool IsWpf => ClassName.StartsWith("HwndWrapper[", StringComparison.Ordinal);
}

internal static unsafe class WindowScan
{
    private const int TextCapacity = 256;

    public static List<TopWindow> All()
    {
        var windows = new List<TopWindow>(256);
        var handle = GCHandle.Alloc(windows);

        try
        {
            Win32.EnumWindows(&Collect, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        return windows;
    }

    [UnmanagedCallersOnly]
    private static int Collect(nint window, nint parameter)
    {
        var windows = (List<TopWindow>)GCHandle.FromIntPtr(parameter).Target!;

        Win32.GetWindowThreadProcessId(window, out var processId);
        windows.Add(new TopWindow(window, (int)processId, Text(window, isClass: true), Text(window, isClass: false), Win32.IsWindowVisible(window)));

        return 1;
    }

    private static string Text(nint window, bool isClass)
    {
        var buffer = stackalloc char[TextCapacity];
        var length = isClass ? Win32.GetClassName(window, buffer, TextCapacity) : Win32.GetWindowText(window, buffer, TextCapacity);

        return length <= 0 ? string.Empty : new string(buffer, 0, length);
    }
}
