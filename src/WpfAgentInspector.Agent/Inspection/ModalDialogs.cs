namespace WpfAgentInspector.Agent.Inspection;

internal static class ModalDialogs
{
    private const string DialogClass = "#32770";
    private const int ClassCapacity = 16;
    private const uint Owner = 4;

#if NET
    private static readonly uint CurrentProcess = (uint)Environment.ProcessId;
#else
    private static readonly uint CurrentProcess = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
#endif

    public static bool AnyOpen()
    {
        var found = false;

        NativeMethods.EnumWindows((window, _) => !(found = IsOwnDialog(window)), IntPtr.Zero);

        return found;
    }

    private static bool BlocksItsOwner(IntPtr window) =>
        NativeMethods.GetWindow(window, Owner) is var owner && (owner == IntPtr.Zero || !NativeMethods.IsWindowEnabled(owner));

    private static bool IsOwnDialog(IntPtr window)
    {
        if (NativeMethods.GetWindowThreadProcessId(window, out var owner) is 0 || owner != CurrentProcess || !NativeMethods.IsWindowVisible(window))
            return false;

        var name = new char[ClassCapacity];
        var length = NativeMethods.GetClassName(window, name, ClassCapacity);

        return length == DialogClass.Length && new string(name, 0, length) == DialogClass && BlocksItsOwner(window);
    }
}
