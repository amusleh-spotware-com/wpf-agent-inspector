using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Running;

namespace WpfAgentInspector.Benchmarks;

public static class Program
{
    public static void Main(string[] args)
    {
        var inProcess = args.Contains("--inProcess", StringComparer.Ordinal) ? args : ["--inProcess", .. args];

        BenchmarkSwitcher.FromAssembly(typeof(ProtocolBenchmarks).Assembly).Run(inProcess, DefaultConfig.Instance.AddDiagnoser(MemoryDiagnoser.Default));
    }
}
