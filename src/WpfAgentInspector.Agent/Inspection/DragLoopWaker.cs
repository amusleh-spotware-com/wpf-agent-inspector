using System.Runtime.InteropServices;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class DragLoopWaker : IDisposable
{
    private const uint MouseMove = 0x0200;
    private const uint KeyDown = 0x0100;
    private const int Escape = 0x1B;
    private const int MovesOrShowsAMenu = 0x1E;
    private const int ClassCapacity = 256;
    private const string WpfWindowClass = "HwndWrapper[";

    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(150);

    private readonly uint thread = NativeMethods.GetCurrentThreadId();
    private readonly Timer timer;

    public DragLoopWaker() => timer = new Timer(Wake, null, Interval, Interval);

    public void Dispose() => timer.Dispose();

    private void Wake(object? state)
    {
        var info = new NativeMethods.GuiThreadInfo { Size = Marshal.SizeOf<NativeMethods.GuiThreadInfo>() };

        if (!NativeMethods.GetGUIThreadInfo(thread, ref info) || !IsDragLoop(info))
            return;

        _ = NativeMethods.PostMessage(info.Capture, MouseMove, IntPtr.Zero, IntPtr.Zero);
        _ = NativeMethods.PostMessage(info.Capture, KeyDown, new IntPtr(Escape), IntPtr.Zero);
    }

    private static bool IsDragLoop(NativeMethods.GuiThreadInfo info) =>
        info.Capture != IntPtr.Zero && (info.Flags & MovesOrShowsAMenu) is 0 && !IsWpfWindow(info.Capture) && !ModalDialogs.AnyOpen();

    private static bool IsWpfWindow(IntPtr window)
    {
        var name = new char[ClassCapacity];
        var length = NativeMethods.GetClassName(window, name, name.Length);

        return new string(name, 0, length).StartsWith(WpfWindowClass, StringComparison.Ordinal);
    }
}
