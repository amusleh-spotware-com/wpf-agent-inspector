namespace WpfAgentInspector.Server.Native;

internal static unsafe class ProcessImage
{
    private const int PathCapacity = 4096;

    public static string? PathOf(int processId)
    {
        using var process = Win32.OpenProcess(Win32.LimitedQueryAccess, false, processId);

        if (process.IsInvalid)
            return null;

        var buffer = stackalloc char[PathCapacity];
        var length = (uint)PathCapacity;

        return Win32.QueryFullProcessImageName(process, 0, buffer, ref length) ? new string(buffer, 0, (int)length) : null;
    }

    public static int ParentOf(int processId)
    {
        using var process = Win32.OpenProcess(Win32.LimitedQueryAccess, false, processId);

        if (process.IsInvalid)
            return 0;

        var status = Win32.NtQueryInformationProcess(process, 0, out var information, (uint)sizeof(Win32.ProcessBasicInformation), out _);

        return status is 0 ? (int)information.ParentProcessId : 0;
    }
}
