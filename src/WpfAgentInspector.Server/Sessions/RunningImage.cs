using System.Diagnostics;
using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.Server.Sessions;

internal sealed record RunningImage(int ProcessId, string Name, string? ImagePath)
{
    public string Label => ProcessId.ToString(CultureInfo.InvariantCulture) + " " + Name;

    public static List<RunningImage> All()
    {
        var processes = Process.GetProcesses();
        List<RunningImage> images = [with(processes.Length)];

        foreach (var process in processes)
        {
            using (process)
                images.Add(new RunningImage(process.Id, process.ProcessName, ProcessImage.PathOf(process.Id)));
        }

        return images;
    }
}
