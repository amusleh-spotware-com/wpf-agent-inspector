using System.Diagnostics;
using System.Windows;

namespace WpfLens.Agent.Inspection;

internal static class RuntimeFacts
{
    public static string Runtime { get; } = Describe();

    public static string ProcessName { get; } = CurrentName();

    public static string Wpf { get; } = typeof(Window).Assembly.GetName().Version?.ToString() ?? "?";

    private static string Describe()
    {
#if NET
        return System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
#else
        return ".NET Framework 4.x (CLR " + Environment.Version.ToString() + ")";
#endif
    }

    private static string CurrentName()
    {
        using var process = Process.GetCurrentProcess();

        return process.ProcessName;
    }
}
