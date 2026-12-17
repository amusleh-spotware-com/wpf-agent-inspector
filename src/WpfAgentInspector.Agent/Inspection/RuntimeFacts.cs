using System.Diagnostics;
using System.Windows;

namespace WpfAgentInspector.Agent.Inspection;

internal static class RuntimeFacts
{
    public static string Runtime { get; } = Describe();

    public static string ProcessName { get; } = CurrentName();

    public static string Wpf { get; } = typeof(Window).Assembly.GetName().Version?.ToString() ?? "?";

#if NET
    private static string Describe() => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
#else
    private static string Describe() => ".NET Framework 4.x (CLR " + Environment.Version.ToString() + ")";
#endif

    private static string CurrentName()
    {
        using var process = Process.GetCurrentProcess();

        return process.ProcessName;
    }
}
