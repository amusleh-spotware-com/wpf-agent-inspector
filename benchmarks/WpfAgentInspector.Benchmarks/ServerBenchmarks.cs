using System.Text.Json;
using BenchmarkDotNet.Attributes;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Guard;

namespace WpfAgentInspector.Benchmarks;

[BenchmarkCategory("Server")]
public class ServerBenchmarks
{
    private const string BashHook = "{\"hook_event_name\":\"PreToolUse\",\"tool_name\":\"Bash\",\"tool_input\":{\"command\":\"dotnet build src/App/App.csproj -c Release\"},\"cwd\":\"C:/repo\",\"session_id\":\"s1\"}";

    private readonly JsonElement schema = JsonElement.Parse("{\"type\":\"object\",\"properties\":{\"element\":{},\"app\":{},\"property\":{},\"equals\":{},\"gone\":{},\"timeoutMs\":{}}}");
    private readonly Dictionary<string, JsonElement> arguments = new(StringComparer.Ordinal) { ["element"] = JsonElement.Parse("\"#Save\""), ["property"] = JsonElement.Parse("\"IsEnabled\""), ["equals"] = JsonElement.Parse("\"True\"") };
    private readonly string hook = BashHook;

    [Benchmark]
    public bool GuardPreToolUse() => GuardPolicy.PreToolUse(HookPayload.Parse(hook), wpfContext: true).Action is GuardAction.Deny;

    [Benchmark]
    public string? ArgumentCheckKnown() => ArgumentCheck.Unknown("wait_for", schema, arguments);
}
