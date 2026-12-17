using BenchmarkDotNet.Attributes;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Benchmarks;

[BenchmarkCategory("Protocol")]
public class ProtocolBenchmarks
{
    private AgentRequest request = null!;
    private AgentReply tree = null!;
    private AgentReply screenshot = null!;
    private ArraySegment<byte> requestFrame;
    private ArraySegment<byte> treeFrame;

    [GlobalSetup]
    public void Setup()
    {
        request = new AgentRequest(7, "get_property", [new("element", "@Controls_StatusBar_UserTimeOffsetView__ComboBox_Offsets_AId"), new("name", "SelectedIndex"), new("depth", "4"), new("max", "200")]);
        tree = new AgentReply(7, true, string.Join('\n', Enumerable.Range(0, 200).Select(static index => "e" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + " Button #SaveButton @Save_AId \"Save Выбрать\" 120x24")), null);
        screenshot = new AgentReply(8, true, "e1 MainWindow 1400x845 px png", new byte[100 * 1024]);
        requestFrame = Copy(request.Encode(new WireWriter(256)));
        treeFrame = Copy(tree.Encode(new WireWriter(256)));
    }

    [Benchmark]
    public int EncodeRequest() => request.Encode(new WireWriter(256)).Count;

    [Benchmark]
    public int DecodeRequest() => AgentRequest.Decode(requestFrame).Arguments.Count;

    [Benchmark]
    public int EncodeTreeReply() => tree.EncodeHead(new WireWriter(ReplyCapacity + System.Text.Encoding.UTF8.GetByteCount(tree.Text))).Count;

    [Benchmark]
    public int DecodeTreeReply() => AgentReply.Decode(treeFrame).Text.Length;

    [Benchmark]
    public int EncodeScreenshotReply() => screenshot.EncodeHead(new WireWriter(ReplyCapacity + System.Text.Encoding.UTF8.GetByteCount(screenshot.Text))).Count;

    private const int HeaderLength = 4;
    private const int ReplyCapacity = 1024;

    private static ArraySegment<byte> Copy(ArraySegment<byte> frame) => new([.. frame.Slice(HeaderLength)]);
}
