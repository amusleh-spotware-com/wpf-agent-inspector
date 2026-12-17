using System.Runtime.InteropServices;

namespace WpfAgentInspector.Server.Native;

internal sealed record ChildWindow(nint Handle, string ClassName, string Text);

internal static unsafe class DialogScan
{
    private const int TextCapacity = 1024;

    public static List<ChildWindow> Children(nint parent)
    {
        var children = new List<ChildWindow>(16);
        var handle = GCHandle.Alloc(children);

        try
        {
            Win32.EnumChildWindows(parent, &Collect, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        return children;
    }

    [UnmanagedCallersOnly]
    private static int Collect(nint window, nint parameter)
    {
        var children = (List<ChildWindow>)GCHandle.FromIntPtr(parameter).Target!;

        if (Win32.IsWindowVisible(window))
            children.Add(new ChildWindow(window, Text(window, isClass: true), Text(window, isClass: false)));

        return 1;
    }

    private static string Text(nint window, bool isClass)
    {
        var buffer = stackalloc char[TextCapacity];
        var length = isClass ? Win32.GetClassName(window, buffer, TextCapacity) : Win32.GetWindowText(window, buffer, TextCapacity);

        return length <= 0 ? string.Empty : new string(buffer, 0, length);
    }

    public static string ClassOf(nint window) => window == 0 ? string.Empty : Text(window, isClass: true);
}
