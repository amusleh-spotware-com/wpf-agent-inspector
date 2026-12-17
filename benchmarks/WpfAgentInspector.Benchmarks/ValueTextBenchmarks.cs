extern alias agent;

using System.Windows.Media;
using agent::WpfAgentInspector.Agent.Inspection;
using BenchmarkDotNet.Attributes;

namespace WpfAgentInspector.Benchmarks;

[BenchmarkCategory("Inspection")]
public class ValueTextBenchmarks
{
    private readonly object number = 1234.5678;
    private readonly object text = new string('x', 300);
    private readonly object brush = Frozen(new SolidColorBrush(Color.FromRgb(0x00, 0x93, 0x45)));
    private readonly object list = Enumerable.Range(0, 55).ToList();

    [Benchmark]
    public string Number() => ValueText.Format(number);

    [Benchmark]
    public string LongText() => ValueText.Format(text);

    [Benchmark]
    public string Brush() => ValueText.Format(brush);

    [Benchmark]
    public string Collection() => ValueText.Format(list);

    private static SolidColorBrush Frozen(SolidColorBrush value)
    {
        value.Freeze();

        return value;
    }
}
