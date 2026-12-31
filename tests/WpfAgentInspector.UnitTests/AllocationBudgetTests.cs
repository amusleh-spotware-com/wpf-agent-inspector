extern alias agent;

using System.Globalization;
using System.Text.Json;
using agent::WpfAgentInspector.Agent.Diagnostics;
using agent::WpfAgentInspector.Agent.Inspection;
using WpfAgentInspector.Protocol;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Guard;

namespace WpfAgentInspector.UnitTests;

public sealed class AllocationBudgetTests
{
    private static readonly JsonElement Schema = JsonElement.Parse("{\"type\":\"object\",\"properties\":{\"element\":{},\"app\":{},\"property\":{},\"equals\":{}}}");

    [Fact]
    public void ArgumentCheck_EveryArgumentKnown_AllocatesAtMostSixtyFourBytes()
    {
        var arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["element"] = JsonElement.Parse("\"#Save\""), ["equals"] = JsonElement.Parse("\"True\"") };

        Assert.InRange(Allocated(() => ArgumentCheck.Unknown("wait_for", Schema, arguments)), 0, 64);
    }

    [Fact]
    public void ReplyHead_OfAScreenshot_DoesNotCopyTheImage()
    {
        var reply = new AgentReply(3, true, "e1 MainWindow 1400x845 px png", new byte[100 * 1024]);

        Assert.InRange(Allocated(() => reply.EncodeHead(new WireWriter(256))), 0, 2 * 1024);
    }

    [Fact]
    public void ReplyHead_PlusTheImage_IsByteForByteTheEncodedFrame()
    {
        var reply = new AgentReply(9, true, "Größe € Выбрать", [1, 2, 3, 4, 5]);
        var head = reply.EncodeHead(new WireWriter(16));

        byte[] joined = [.. head, .. reply.Binary!];

        Assert.Equal(reply.Encode(new WireWriter(16)).ToArray(), joined);
        Assert.Equal(new AgentReply(9, false, "x", null).Encode(new WireWriter(16)).ToArray(), new AgentReply(9, false, "x", null).EncodeHead(new WireWriter(16)).ToArray());
    }

    [Fact]
    public void TreeDiff_OfThreeThousandNodes_StaysUnderItsBudget()
    {
        var lines = Enumerable.Range(0, 3000).Select(static index => "e" + index.ToString(CultureInfo.InvariantCulture) + " Border 120x24").ToList();
        var before = new TreeCapture(lines, false, new object());
        var after = new TreeCapture([.. lines.Select(static (line, index) => index % 300 == 7 ? line + " collapsed" : line)], false, before.Root);

        Assert.InRange(Allocated(() => TreeSnapshot.Diff(before, after)), 0, 400 * 1024);
    }

    [Fact]
    public void Guard_ACommandThatNamesNothingGuarded_AllocatesAtMostFiveHundredBytes()
    {
        var payload = new HookPayload("PreToolUse", "Bash", "git log --oneline -20 && ls src", string.Empty, ".", "s");

        Assert.InRange(Allocated(() => GuardPolicy.IsReplaced(payload) || UiSteps.Classify(payload) is not UiStep.None ? payload : null), 0, 512);
    }

    [Fact]
    public void SentCall_OfAnInteract_AllocatesAtMostOneKilobyte()
    {
        KeyValuePair<string, string>[] arguments = [new("element", "#SaveButton"), new("action", "click")];

        Assert.InRange(Allocated(() => WpfAgentInspector.Server.Sessions.SentCall.Describe("interact", arguments)), 0, 1024);
    }

    [Fact]
    public void WatchedChange_PastTheCallerBudget_AsksForItWithoutAllocating()
    {
        var budget = new CallerBudget();

        Assert.Equal(250, Enumerable.Range(1, 250).Count(_ => budget.Allows(0)));
        Assert.Equal(0, Allocated(() => budget.Allows(0) ? budget : null));
    }

    private static long Allocated(Func<object?> work)
    {
        work();

        var start = GC.GetAllocatedBytesForCurrentThread();

        GC.KeepAlive(work());

        return GC.GetAllocatedBytesForCurrentThread() - start;
    }
}
