namespace WpfAgentInspector.Boot;

public static class BootCodes
{
    public const uint Failure = 0xB0070000;
    public const uint BadRequest = Failure | 1;
    public const uint NoHostFxr = Failure | 2;
    public const uint HostFxrExports = Failure | 3;
    public const uint InitializeRuntime = Failure | 4;
    public const uint RuntimeDelegate = Failure | 5;
    public const uint LoadAssembly = Failure | 6;
    public const uint NoClr = Failure | 7;
    public const uint MetaHost = Failure | 8;
    public const uint NoFrameworkRuntime = Failure | 9;
    public const uint RuntimeHost = Failure | 10;
    public const uint Execute = Failure | 11;
    public const uint Unexpected = Failure | 0xFF;

    public static bool IsFailure(uint code) => (code & 0xFFFF0000) == Failure;

    public static string Describe(uint code) => code switch
    {
        BadRequest => "the bootstrap request was malformed",
        NoHostFxr => "hostfxr.dll is not loaded in the target - it is not a framework-dependent .NET app (single-file and self-contained hosts cannot be attached; launch them with WpfAgentInspector instead)",
        HostFxrExports => "hostfxr.dll in the target lacks the hosting exports (.NET Core 3.0 or later is required)",
        InitializeRuntime => "hostfxr refused to join the running runtime",
        RuntimeDelegate => "hostfxr did not hand out the assembly loader",
        LoadAssembly => "the agent assembly could not be loaded into the target runtime",
        NoClr => "mscoree.dll is not loaded in the target - it is not a .NET Framework app",
        MetaHost => "the CLR meta host could not be created",
        NoFrameworkRuntime => "no CLR v4 runtime is loaded in the target",
        RuntimeHost => "the CLR runtime host interface was refused",
        Execute => "ExecuteInDefaultAppDomain failed to run the agent",
        Unexpected => "the bootstrap failed unexpectedly",
        _ => "bootstrap code 0x" + code.ToString("X8", System.Globalization.CultureInfo.InvariantCulture),
    };
}
