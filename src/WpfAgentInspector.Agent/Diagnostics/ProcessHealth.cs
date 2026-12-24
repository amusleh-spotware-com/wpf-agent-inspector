using System.Diagnostics;
using System.Runtime.InteropServices;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal readonly record struct Collections(int Gen0, int Gen1, int Gen2)
{
    public static Collections Now() => new(GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));

    public Collections Since(Collections before) => new(Gen0 - before.Gen0, Gen1 - before.Gen1, Gen2 - before.Gen2);
}

internal sealed record NativeObjects(int Handles, int Gdi, int User, int Threads)
{
    private const uint GdiObjects = 0;
    private const uint UserObjects = 1;

    public static NativeObjects Of(Process process) =>
        new(process.HandleCount, (int)GetGuiResources(process.Handle, GdiObjects), (int)GetGuiResources(process.Handle, UserObjects), process.Threads.Count);

    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr process, uint kind);
}

internal sealed record ProcessHealth(long WorkingSet, long ManagedHeap, Collections Collections, NativeObjects Native)
{
    private const double Megabyte = 1024 * 1024;

    public static ProcessHealth Take(Collections before)
    {
        using var process = Process.GetCurrentProcess();

        return new ProcessHealth(process.WorkingSet64, GC.GetTotalMemory(forceFullCollection: false), Collections.Now().Since(before), NativeObjects.Of(process));
    }

    public string Render() =>
        Texts.Invariant($"process: working set {WorkingSet / Megabyte:0} MB, managed heap {ManagedHeap / Megabyte:0} MB, collections gen0 +{Collections.Gen0} gen1 +{Collections.Gen1} gen2 +{Collections.Gen2}, handles {Native.Handles}, GDI {Native.Gdi}, USER {Native.User}, threads {Native.Threads}");
}
