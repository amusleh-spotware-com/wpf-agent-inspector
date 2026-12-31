extern alias agent;

using System.ComponentModel;
using System.Runtime.CompilerServices;
using agent::WpfAgentInspector.Agent.Diagnostics;
using BenchmarkDotNet.Attributes;

namespace WpfAgentInspector.Benchmarks;

[BenchmarkCategory("Diagnostics")]
public class WatchBenchmarks
{
    private readonly Switch model = new();

    [GlobalSetup(Target = nameof(WatchedChange))]
    public void Watch() => PropertyWatches.Start(model, nameof(Switch.IsOn));

    [GlobalCleanup(Target = nameof(WatchedChange))]
    public void Unwatch() => PropertyWatches.Stop(null, null);

    [Benchmark]
    [Arguments(10)]
    [Arguments(30)]
    [Arguments(60)]
    public string Caller(int framesBelow) => Nested(framesBelow);

    [Benchmark]
    public bool WatchedChange() => model.Flip();

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    private static string Nested(int left) => left is 0 ? AppFrames.Caller() : Nested(left - 1);

    private sealed class Switch : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public bool IsOn { get; private set; }

        public bool Flip()
        {
            IsOn = !IsOn;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsOn)));

            return IsOn;
        }
    }
}
