using System.Diagnostics;
using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.Server.Sessions;

internal static class ServerFamily
{
    public static HashSet<int> Ids()
    {
        HashSet<int> family = [];
        var current = Environment.ProcessId;

        while (current > 0 && family.Add(current))
            current = LivingParentOf(current);

        return family;
    }

    private static int LivingParentOf(int processId)
    {
        var parent = ProcessImage.ParentOf(processId);

        return StartOf(parent) is { } parentStart && StartOf(processId) is { } start && parentStart > start ? 0 : parent;
    }

    private static DateTime? StartOf(int processId)
    {
        if (processId <= 0 || !Process.TryGetProcessById(processId, out var process))
            return null;

        using (process)
        {
            try
            {
                return process.StartTime;
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                return null;
            }
        }
    }
}
