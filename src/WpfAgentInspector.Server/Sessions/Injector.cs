using Microsoft.Win32.SafeHandles;
using WpfAgentInspector.Boot;
using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.Server.Sessions;

internal static class Injector
{
    private const string AgentType = "WpfAgentInspector.Agent.Hosting.AgentEntry";
    private static readonly TimeSpan ThreadDeadline = TimeSpan.FromSeconds(30);

    public static async Task<uint> InjectAsync(TargetProcess target, AgentFiles files, CancellationToken cancellationToken)
    {
        var framework = AgentFiles.FrameworkFor(target);
        var agent = await files.AgentAsync(framework, cancellationToken).ConfigureAwait(false);
        var boot = await files.BootAsync(target.Rid, cancellationToken).ConfigureAwait(false);
        var request = await RequestAsync(target, files, agent, cancellationToken).ConfigureAwait(false);

        using var process = Win32.OpenProcess(Win32.InjectAccess, false, target.ProcessId);

        if (process.IsInvalid)
            throw ServerErrors.AttachFailed("cannot open pid " + target.ProcessId.ToString(CultureInfo.InvariantCulture) + " for injection (error " + System.Runtime.InteropServices.Marshal.GetLastPInvokeError().ToString(CultureInfo.InvariantCulture) + ")", "run the agent host at the same or higher integrity as the app - an elevated app needs an elevated WpfAgentInspector");

        var module = await LoadLibraryAsync(process, target, boot, cancellationToken).ConfigureAwait(false);
        var export = PeExports.Find(await File.ReadAllBytesAsync(boot, cancellationToken).ConfigureAwait(false), "WpfAgentInspectorBoot")
            ?? throw ServerErrors.AttachFailed("the bootstrap has no WpfAgentInspectorBoot export", "reinstall the tool");

        return await RunRemoteAsync(process, module + (nint)export, request.Render()).ConfigureAwait(false);
    }

    private static async Task<BootRequest> RequestAsync(TargetProcess target, AgentFiles files, string agent, CancellationToken cancellationToken)
    {
        var log = files.LogPath();

        Directory.CreateDirectory(Path.GetDirectoryName(log)!);

        if (target.Runtime is RuntimeKind.Framework)
            return new BootRequest("framework", agent, string.Empty, AgentType, "Start", "injected", log);

        var config = await RuntimeConfig.WriteAsync(files.CacheRoot, target.RuntimeVersion, cancellationToken).ConfigureAwait(false);

        return new BootRequest("core", agent, config, AgentType + ", WpfAgentInspector.Agent", "StartNative", "injected", log);
    }

    private static async Task<nint> LoadLibraryAsync(SafeProcessHandle process, TargetProcess target, string boot, CancellationToken cancellationToken)
    {
        if (target.Module("kernel32.dll") is not { } kernel32)
            throw ServerErrors.AttachFailed("kernel32.dll is not mapped in pid " + target.ProcessId.ToString(CultureInfo.InvariantCulture), "retry once the app has finished starting");

        var image = ImagePath(kernel32.Path, target.Architecture);
        var loadLibrary = PeExports.Find(await File.ReadAllBytesAsync(image, cancellationToken).ConfigureAwait(false), "LoadLibraryW")
            ?? throw ServerErrors.AttachFailed("LoadLibraryW was not found in " + image, "report this Windows build");
        var code = await RunRemoteAsync(process, kernel32.Base + (nint)loadLibrary, boot).ConfigureAwait(false);

        if (LoadFailed(code, target.Architecture))
            throw ServerErrors.AttachFailed("the app could not load the bootstrap " + boot + " (remote status 0x" + code.ToString("X8", CultureInfo.InvariantCulture) + ")", "check that the bootstrap matches the app's architecture (" + target.Rid + ")");

        return ProcessModules.Read(process).FirstOrDefault(module => module.Path.Equals(boot, StringComparison.OrdinalIgnoreCase))?.Base
            ?? throw ServerErrors.AttachFailed("the bootstrap loaded but its base address was not found", "retry the attach");
    }

    private static async Task<uint> RunRemoteAsync(SafeProcessHandle process, nint start, string argument)
    {
        var bytes = Encoding.Unicode.GetBytes(argument + "\0");
        var memory = Win32.VirtualAllocEx(process, 0, (nuint)bytes.Length, Win32.CommitReserve, Win32.ReadWrite);

        if (memory == 0)
            throw ServerErrors.AttachFailed("VirtualAllocEx failed in the target", "retry, or check that no security product blocks it");

        try
        {
            Write(process, memory, bytes);

            var outcome = await StartThreadAsync(process, start, memory).ConfigureAwait(false);

            Win32.VirtualFreeEx(process, memory, 0, Win32.Release);

            return outcome;
        }
        catch (ThreadNotStartedException exception)
        {
            Win32.VirtualFreeEx(process, memory, 0, Win32.Release);

            throw ServerErrors.AttachFailed(exception.Message, "run WpfAgentInspector at the same integrity level as the app");
        }
    }

    private static unsafe void Write(SafeProcessHandle process, nint memory, byte[] bytes)
    {
        fixed (byte* buffer = bytes)
        {
            if (!Win32.WriteProcessMemory(process, memory, buffer, (nuint)bytes.Length, out _))
                throw new ThreadNotStartedException("WriteProcessMemory failed in the target");
        }
    }

    private static async Task<uint> StartThreadAsync(SafeProcessHandle process, nint start, nint parameter)
    {
        using var thread = Win32.CreateRemoteThread(process, 0, 0, start, parameter, 0, out _);

        if (thread.IsInvalid)
            throw new ThreadNotStartedException("CreateRemoteThread at 0x" + start.ToString("X", CultureInfo.InvariantCulture) + " failed (error " + System.Runtime.InteropServices.Marshal.GetLastPInvokeError().ToString(CultureInfo.InvariantCulture) + ")");

        if (!await ThreadWait.ExitedAsync(thread, ThreadDeadline, CancellationToken.None).ConfigureAwait(false))
            throw ServerErrors.AttachFailed("the remote thread did not finish within 30 s", "the app may be deadlocked during startup; retry once it responds");

        return Win32.GetExitCodeThread(thread, out var code) ? code : throw ServerErrors.AttachFailed("the remote thread's exit code was unreadable", "retry the attach");
    }

    private const uint CrashStatus = 0xC0000000;

    public static bool LoadFailed(uint exitCode, TargetArchitecture architecture) =>
        exitCode is 0 || (architecture is TargetArchitecture.X86 && exitCode >= CrashStatus);

    private sealed class ThreadNotStartedException(string message) : Exception(message);

    public static string ImagePath(string reported, TargetArchitecture architecture)
    {
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);

        return architecture is TargetArchitecture.X86 && reported.StartsWith(system + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), reported[(system.Length + 1)..])
            : reported;
    }
}
