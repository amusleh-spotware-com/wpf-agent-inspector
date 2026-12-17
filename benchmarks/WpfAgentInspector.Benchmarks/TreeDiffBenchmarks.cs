extern alias agent;

using agent::WpfAgentInspector.Agent.Inspection;
using BenchmarkDotNet.Attributes;

namespace WpfAgentInspector.Benchmarks;

[BenchmarkCategory("Inspection")]
public class TreeDiffBenchmarks
{
    private TreeCapture before = null!;
    private TreeCapture after = null!;

    [Params(300, 3000)]
    public int Nodes { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var lines = Enumerable.Range(0, Nodes).Select(static index => "e" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + " Border 120x24").ToList();
        var changed = lines.Select((line, index) => index % 300 == 7 ? line + " collapsed" : line).ToList();

        before = new TreeCapture(lines, false, new object());
        after = new TreeCapture(changed, false, before.Root);
    }

    [Benchmark]
    public string Diff() => TreeSnapshot.Diff(before, after);
}
