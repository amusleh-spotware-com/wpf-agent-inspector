using System.Text.Json;
using BenchmarkDotNet.Attributes;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Guard;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.Benchmarks;

[BenchmarkCategory("Server")]
public class ServerBenchmarks
{
    private const string BashHook = "{\"hook_event_name\":\"PreToolUse\",\"tool_name\":\"Bash\",\"tool_input\":{\"command\":\"dotnet build src/App/App.csproj -c Release\"},\"cwd\":\"C:/repo\",\"session_id\":\"s1\"}";

    private readonly JsonElement schema = JsonElement.Parse("{\"type\":\"object\",\"properties\":{\"element\":{},\"app\":{},\"property\":{},\"equals\":{},\"gone\":{},\"timeoutMs\":{}}}");
    private readonly Dictionary<string, JsonElement> arguments = new(StringComparer.Ordinal) { ["element"] = JsonElement.Parse("\"#Save\""), ["property"] = JsonElement.Parse("\"IsEnabled\""), ["equals"] = JsonElement.Parse("\"True\"") };
    private readonly KeyValuePair<string, string>[] interact = [new("element", "#Save"), new("action", "click"), new("value", "none")];
    private readonly string hook = BashHook;
    private readonly string namingHook = "{\"hook_event_name\":\"PreToolUse\",\"tool_name\":\"Bash\",\"tool_input\":{\"command\":\"cat > T.cs <<'EOF'\\nusing FlaUI.Core;\\nEOF\"},\"cwd\":\"C:/repo\",\"session_id\":\"s1\"}";

    [Benchmark]
    public bool GuardPreToolUse() => GuardPolicy.PreToolUse(HookPayload.Parse(hook), wpfContext: true).Action is GuardAction.Deny;

    [Benchmark]
    public bool GuardPreToolUseNamingALibrary() => GuardPolicy.PreToolUse(HookPayload.Parse(namingHook), wpfContext: true).Action is GuardAction.Deny;

    [Benchmark]
    public string SentCallOfAnInteract() => SentCall.Describe("interact", interact);

    [Benchmark]
    public string? ArgumentCheckKnown() => ArgumentCheck.Unknown("wait_for", schema, arguments);
}
