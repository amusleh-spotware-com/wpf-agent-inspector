using WpfAgentInspector.Server.Sessions;
using WpfAgentInspector.Server.Updates;

namespace WpfAgentInspector.Server.Install;

internal static class Doctor
{
    private static readonly string[] Frameworks = ["net462", "net8.0-windows", "net11.0-windows"];
    private static readonly string[] Rids = ["win-x64", "win-x86", "win-arm64"];

    public static async Task<string> RunAsync(CancellationToken cancellationToken)
    {
        var files = AgentFiles.Default();
        var lines = new List<string>
        {
            "version " + UpdateSettings.Informational + "  " + Environment.ProcessPath + "  .NET " + Environment.Version,
            "cache " + files.CacheRoot,
        };

        lines.AddRange(Frameworks.Select(framework => Check("agent " + framework, files.SourceAgent(framework))));
        lines.AddRange(Rids.Select(rid => Check("bootstrap " + rid, files.SourceBoot(rid))));

        foreach (var client in ClientRegistrar.Known())
            lines.Add(await ClientRegistrar.DescribeAsync(client, cancellationToken).ConfigureAwait(false));

        lines.AddRange(VmServers.Describe(await VmServers.RegisteredAsync(ClientRegistrar.Known(), cancellationToken).ConfigureAwait(false)));

        var assets = await ClientRegistrar.AssetsAsync(cancellationToken).ConfigureAwait(false);

        lines.Add("skill " + State(assets.SkillInstalled, assets.SkillCurrent) + "  " + ClientRegistrar.SkillPath());
        lines.Add("guard " + State(assets.GuardInstalled, assets.GuardCurrent) + (assets.GuardStrict ? " (strict)" : string.Empty) + "  " + ClientRegistrar.SettingsPath());
        lines.AddRange(ProcessCatalog.Running().Select(static app => "wpf app " + app.ProcessId.ToString(CultureInfo.InvariantCulture) + " " + app.Name + (app.AgentRunning ? " (agent running)" : string.Empty)));

        return string.Join('\n', lines);
    }

    private static string Check(string label, string path) => label + (File.Exists(path) ? " ok" : " MISSING") + "  " + path;

    private static string State(bool installed, bool current) => (installed, current) switch
    {
        (false, _) => "absent - run: wpf-agent-inspector install --skill --guard",
        (true, false) => "stale - the next serve refreshes it",
        _ => "current",
    };
}
