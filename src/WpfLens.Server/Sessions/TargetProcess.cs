using Microsoft.Win32.SafeHandles;
using WpfLens.Server.Native;

namespace WpfLens.Server.Sessions;

internal enum RuntimeKind
{
    Unknown,
    Core,
    Framework,
}

internal enum TargetArchitecture
{
    Unknown,
    X64,
    X86,
    Arm64,
}

internal sealed record TargetProcess(int ProcessId, string Name, string Title, RuntimeKind Runtime, string RuntimeVersion, TargetArchitecture Architecture, IReadOnlyList<ModuleInfo> Modules)
{
    public string RuntimeText => Runtime switch
    {
        RuntimeKind.Core => ".NET " + RuntimeVersion,
        RuntimeKind.Framework => ".NET Framework",
        _ => "unknown runtime",
    };

    public string Rid => Architecture switch
    {
        TargetArchitecture.X64 => "win-x64",
        TargetArchitecture.X86 => "win-x86",
        TargetArchitecture.Arm64 => "win-arm64",
        _ => "unknown",
    };

    public string Summary => ProcessId.ToString(CultureInfo.InvariantCulture) + " " + Name + (Title.Length > 0 ? " \"" + Title + "\"" : string.Empty);

    public static TargetProcess Inspect(int processId, string name, string title)
    {
        using var process = Win32.OpenProcess(Win32.QueryAccess, false, processId);

        if (process.IsInvalid)
            return new TargetProcess(processId, name, title, RuntimeKind.Unknown, string.Empty, TargetArchitecture.Unknown, []);

        var modules = ProcessModules.Read(process);
        var (runtime, version) = RuntimeOf(modules);

        return new TargetProcess(processId, name, title, runtime, version, ArchitectureOf(process), modules);
    }

    public ModuleInfo? Module(string fileName) => Modules.FirstOrDefault(module => module.Named(fileName));

    private static (RuntimeKind Runtime, string Version) RuntimeOf(List<ModuleInfo> modules)
    {
        if (modules.FirstOrDefault(static module => module.Named("coreclr.dll")) is { } core)
            return (RuntimeKind.Core, Path.GetFileName(Path.GetDirectoryName(core.Path)) ?? string.Empty);

        return modules.Any(static module => module.Named("clr.dll")) ? (RuntimeKind.Framework, "4") : (RuntimeKind.Unknown, string.Empty);
    }

    private static TargetArchitecture ArchitectureOf(SafeProcessHandle process)
    {
        if (!Win32.IsWow64Process2(process, out var processMachine, out var nativeMachine))
            return TargetArchitecture.Unknown;

        return (processMachine is Win32.MachineUnknown ? nativeMachine : processMachine) switch
        {
            Win32.MachineX64 => TargetArchitecture.X64,
            Win32.MachineX86 => TargetArchitecture.X86,
            Win32.MachineArm64 => TargetArchitecture.Arm64,
            _ => TargetArchitecture.Unknown,
        };
    }
}
