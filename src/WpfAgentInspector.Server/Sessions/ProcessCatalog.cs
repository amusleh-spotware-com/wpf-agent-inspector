using System.Diagnostics;
using WpfAgentInspector.Protocol;
using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.Server.Sessions;

internal sealed record WpfApp(int ProcessId, string Name, string Title, bool AgentRunning);

internal static class ProcessCatalog
{
    public static List<WpfApp> Running()
    {
        var self = Environment.ProcessId;
        var windows = WindowScan.All();
        var apps = new List<WpfApp>();

        foreach (var group in windows.Where(window => window.IsWpf && window.ProcessId != self).GroupBy(static window => window.ProcessId))
        {
            if (NameOf(group.Key) is { } name)
                apps.Add(new WpfApp(group.Key, name, TitleOf(group), AgentPipe.Exists(group.Key)));
        }

        apps.Sort(static (left, right) => left.ProcessId.CompareTo(right.ProcessId));

        return apps;
    }

    public static string? NameOf(int processId)
    {
        if (!Process.TryGetProcessById(processId, out var process))
            return null;

        using (process)
            return process.HasExited ? null : process.ProcessName;
    }

    public static bool IsAlive(int processId) => NameOf(processId) is not null;

    public static bool HasWpfWindow(int processId) =>
        WindowScan.All().Any(window => window.ProcessId == processId && window.IsWpf && window.Visible);

    private static string TitleOf(IEnumerable<TopWindow> windows) =>
        windows.Where(static window => window.Visible && window.Title.Length > 0).Select(static window => window.Title).FirstOrDefault() ?? string.Empty;
}

internal static class AgentPipe
{
    public static bool Exists(int processId) =>
        Win32.WaitNamedPipe(@"\\.\pipe\" + ProtocolInfo.PipeName(processId), 1)
        || System.Runtime.InteropServices.Marshal.GetLastPInvokeError() is not Win32.ErrorFileNotFound;
}
