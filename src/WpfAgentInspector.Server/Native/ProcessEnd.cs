using Microsoft.Win32.SafeHandles;

namespace WpfAgentInspector.Server.Native;

internal readonly record struct ProcessEnd(int? ExitCode, DateTimeOffset? At)
{
    public static ProcessEnd Read(SafeProcessHandle process) =>
        new(CodeOf(process), TimeOf(process));

    private static int? CodeOf(SafeProcessHandle process) =>
        Win32.GetExitCodeProcess(process, out var code) ? code : null;

    private static DateTimeOffset? TimeOf(SafeProcessHandle process) =>
        Win32.GetProcessTimes(process, out _, out var exited, out _, out _) && exited > 0 ? DateTimeOffset.FromFileTime(exited) : null;
}
