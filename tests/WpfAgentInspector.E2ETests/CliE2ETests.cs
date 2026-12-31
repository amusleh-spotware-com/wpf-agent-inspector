using System.Diagnostics;
using System.Net;
using System.Text.Json.Nodes;

namespace WpfAgentInspector.E2ETests;

public sealed class CliE2ETests
{
    [Fact]
    public async Task Guard_DeniesAScreenCaptureInAWpfWorkspace()
    {
        var payload = new JsonObject { ["hook_event_name"] = "PreToolUse", ["tool_name"] = "Bash", ["tool_input"] = new JsonObject { ["command"] = "python -c \"import pyautogui; pyautogui.screenshot()\"" }, ["cwd"] = Repository.Root };
        var (exit, output) = await RunAsync(["guard"], payload.ToJsonString(), []);

        Assert.Equal(0, exit);
        Assert.Contains("\"permissionDecision\":\"deny\"", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Guard_SessionStart_AnnouncesWpfAgentInspectorInAWpfWorkspace()
    {
        var payload = new JsonObject { ["hook_event_name"] = "SessionStart", ["cwd"] = Repository.Root };
        var (_, output) = await RunAsync(["guard", "--session"], payload.ToJsonString(), []);

        Assert.Contains("additionalContext", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Install_RegistersTheServerSkillAndHooks()
    {
        var claude = Repository.IsolatedDirectory("claude");
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["CLAUDE_CONFIG_DIR"] = claude, ["WPF_AGENT_INSPECTOR_HOME"] = Repository.IsolatedDirectory("home") };
        var (exit, output) = await RunAsync(["install", "--client", "claude-code", "--skill", "--guard"], string.Empty, environment);

        Assert.Equal(0, exit);
        Assert.Contains("registered claude-code", output, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(claude, "skills", "wpf-agent-inspector", "SKILL.md")));
        Assert.Contains("wpf-agent-inspector guard --post", await File.ReadAllTextAsync(Path.Combine(claude, "settings.json"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Contains("\"wpf-agent-inspector\"", await File.ReadAllTextAsync(Path.Combine(claude, ".claude.json"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Install_WithClaudeOnPath_RegistersThroughTheCli_AndUninstallRemovesItTheSameWay()
    {
        var claude = Repository.IsolatedDirectory("claude-cli");
        var config = Path.Combine(claude, ".claude.json");
        var fake = await FakeClaude.CreateAsync(TestContext.Current.CancellationToken);
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["CLAUDE_CONFIG_DIR"] = claude, ["WPF_AGENT_INSPECTOR_HOME"] = Repository.IsolatedDirectory("home-cli"), ["PATH"] = fake.Path };
        var (installed, registered) = await RunAsync(["install", "--client", "claude-code"], string.Empty, environment);
        var (_, doctor) = await RunAsync(["doctor"], string.Empty, environment);
        var (uninstalled, removed) = await RunAsync(["uninstall", "--client", "claude-code"], string.Empty, environment);

        Assert.Equal((0, 0), (installed, uninstalled));
        Assert.Equal("registered claude-code -> " + config + " (through claude mcp add)" + Environment.NewLine, registered);
        Assert.Contains("client claude-code Registered  " + config, doctor, StringComparison.Ordinal);
        Assert.Equal("removed wpf-agent-inspector from claude-code (through claude mcp remove)" + Environment.NewLine, removed);
        Assert.Equal(["mcp add --scope user wpf-agent-inspector -- wpf-agent-inspector serve", "mcp remove --scope user wpf-agent-inspector"], await fake.CallsAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Doctor_WithoutAnEntry_NamesTheFileItReadAndTheAdvice()
    {
        var claude = Repository.IsolatedDirectory("claude-missing");
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["CLAUDE_CONFIG_DIR"] = claude, ["WPF_AGENT_INSPECTOR_HOME"] = Repository.IsolatedDirectory("home-missing") };
        var (_, output) = await RunAsync(["doctor"], string.Empty, environment);

        Assert.Contains("client claude-code NotFound  " + Path.Combine(claude, ".claude.json"), output, StringComparison.Ordinal);
        Assert.Contains("close every Claude Code session and run install once more", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Install_GuardStrict_AddsTheDenyingHook_AndGuardRemovesIt()
    {
        var claude = Repository.IsolatedDirectory("claude-strict");
        var settings = Path.Combine(claude, "settings.json");
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["CLAUDE_CONFIG_DIR"] = claude, ["WPF_AGENT_INSPECTOR_HOME"] = Repository.IsolatedDirectory("home-strict") };

        await RunAsync(["install", "--client", "claude-code", "--guard-strict"], string.Empty, environment);
        Assert.Contains("wpf-agent-inspector guard --strict", await File.ReadAllTextAsync(settings, TestContext.Current.CancellationToken), StringComparison.Ordinal);

        var (_, output) = await RunAsync(["install", "--client", "claude-code", "--guard"], string.Empty, environment);
        var (_, doctor) = await RunAsync(["doctor"], string.Empty, environment);

        Assert.Contains("removed the hook that denied commands", output, StringComparison.Ordinal);
        Assert.DoesNotContain("PreToolUse", await File.ReadAllTextAsync(settings, TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Contains("guard current  ", doctor, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Guard_Strict_AllowsTestCodeThatNamesAUiLibrary()
    {
        var payload = new JsonObject { ["hook_event_name"] = "PreToolUse", ["tool_name"] = "Bash", ["tool_input"] = new JsonObject { ["command"] = "cat > T.cs <<'EOF'\nusing FlaUI.Core;\nEOF" }, ["cwd"] = Repository.Root };
        var (exit, output) = await RunAsync(["guard", "--strict"], payload.ToJsonString(), []);

        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, output.Trim());
    }

    [Theory]
    [InlineData("mcp__terse-sharp__build", true)]
    [InlineData("mcp__terse-sharp__run_tests", false)]
    public async Task Guard_Post_RemindsOnTheFirstBuildAfterAUiEdit_AndOnlyThen(string tool, bool reminded)
    {
        var home = Repository.IsolatedDirectory("home-post");
        var project = Repository.IsolatedDirectory("wpf-project");
        var view = Path.Combine(project, "MainWindow.xaml");

        await File.WriteAllTextAsync(Path.Combine(project, "App.slnx"), "<Solution />", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(project, "App.csproj"), "<Project><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(view, "<Window />", TestContext.Current.CancellationToken);

        Assert.Equal(string.Empty, await PostAsync(home, tool, []));
        Assert.Equal(string.Empty, await PostAsync(home, "mcp__terse-sharp__edit_text", new JsonObject { ["edits"] = new JsonArray(new JsonObject { ["path"] = view }) }));
        Assert.Equal(reminded, (await PostAsync(home, tool, [])).Contains("audit_ui, and one assert per criterion", StringComparison.Ordinal));
        Assert.Equal(string.Empty, await PostAsync(home, tool, []));
    }

    [Fact]
    public async Task Guard_Post_AfterAScreenScript_NamesTheVmSteps_OnceASession()
    {
        var home = Repository.IsolatedDirectory("home-script");
        var script = new JsonObject { ["command"] = "python -c \"import pyautogui; pyautogui.screenshot()\"" };

        Assert.Contains(" user settings - to get one: wpf-agent-inspector bundle --out", await PostAsync(home, "Bash", script), StringComparison.Ordinal);
        Assert.Equal(string.Empty, await PostAsync(home, "Bash", script));
    }

    [Fact]
    public async Task Doctor_SaysWhetherAVmServerIsRegistered()
    {
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["CLAUDE_CONFIG_DIR"] = Repository.IsolatedDirectory("claude-vm"), ["WPF_AGENT_INSPECTOR_HOME"] = Repository.IsolatedDirectory("home-vm") };
        var (_, before) = await RunAsync(["doctor"], string.Empty, environment);

        await RunAsync(["install", "--client", "claude-code", "--remote", "http://10.0.0.5:5590/mcp", "--token", "secret", "--name", "wpf-agent-inspector-vm"], string.Empty, environment);

        var (_, after) = await RunAsync(["doctor"], string.Empty, environment);

        Assert.Contains("vm server not found (no remote entry named wpf-agent-inspector* in the user settings of the clients above) - to get one: ", before, StringComparison.Ordinal);
        Assert.Contains("vm server wpf-agent-inspector-vm registered with claude-code  http://10.0.0.5:5590/mcp", after, StringComparison.Ordinal);
    }

    private static async Task<string> PostAsync(string home, string tool, JsonObject input)
    {
        var payload = new JsonObject { ["hook_event_name"] = "PostToolUse", ["tool_name"] = tool, ["tool_input"] = input.DeepClone(), ["cwd"] = Repository.Root, ["session_id"] = "e2e" };
        var (_, output) = await RunAsync(["guard", "--post"], payload.ToJsonString(), new Dictionary<string, string>(StringComparer.Ordinal) { ["WPF_AGENT_INSPECTOR_HOME"] = home });

        return output.Trim();
    }

    [Fact]
    public async Task Doctor_ChecksThePayload()
    {
        var (exit, output) = await RunAsync(["doctor"], string.Empty, new Dictionary<string, string>(StringComparer.Ordinal) { ["WPF_AGENT_INSPECTOR_HOME"] = Repository.IsolatedDirectory("home") });

        Assert.Equal(0, exit);
        Assert.Contains("agent net462 ok", output, StringComparison.Ordinal);
        Assert.Contains("agent net11.0-windows ok", output, StringComparison.Ordinal);
        Assert.Contains("bootstrap win-x64 ok", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Call_RecordStart_IsRefusedBecauseTheProcessEndsWithTheCall()
    {
        var (exit, output) = await RunAsync(["call", "record", "--json", "{\"action\":\"start\"}"], string.Empty, []);

        Assert.Equal(2, exit);
        Assert.StartsWith("ERROR InvalidArgument: 'call' runs one tool and exits", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Version_PrintsTheInformationalVersion()
    {
        var (exit, output) = await RunAsync(["--version"], string.Empty, []);

        Assert.Equal(0, exit);
        Assert.Matches(@"^\d+\.\d+\.\d+", output);
    }

    [Fact]
    public async Task Serve_WithANewerRelease_AppendsTheUpdateNoticeToAToolAnswer()
    {
        using var listener = RedirectTo("v99.0.0", out var url);
        var environment = ServerProcess.IsolatedEnvironment();

        environment.Remove("WPF_AGENT_INSPECTOR_UPDATE");
        environment["WPF_AGENT_INSPECTOR_UPDATE_URL"] = url;

        await using var server = await ServerProcess.StartAsync(environment, TestContext.Current.CancellationToken);
        var answers = new List<string>();

        for (var attempt = 0; attempt < 50 && !answers.Any(static answer => answer.Contains("UPDATE wpf-agent-inspector", StringComparison.Ordinal)); attempt++)
        {
            answers.Add(await server.CallAsync("list_apps", Args.Of(), TestContext.Current.CancellationToken));
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Contains(answers, static answer => answer.EndsWith("-> 99.0.0 is available - run: dotnet tool update -g WpfAgentInspector", StringComparison.Ordinal));
        Assert.Single(answers, static answer => answer.Contains("UPDATE wpf-agent-inspector", StringComparison.Ordinal));
    }

    private static HttpListener RedirectTo(string tag, out string url)
    {
        var listener = new HttpListener();

        url = "http://127.0.0.1:" + Random.Shared.Next(41000, 49000).ToString(CultureInfo.InvariantCulture) + "/latest/";
        listener.Prefixes.Add(url);
        listener.Start();
        _ = Task.Run(async () =>
        {
            var context = await listener.GetContextAsync();

            context.Response.StatusCode = 302;
            context.Response.RedirectLocation = "https://github.com/amusleh-spotware-com/wpf-agent-inspector/releases/tag/" + tag;
            context.Response.Close();
        });

        return listener;
    }

    private static async Task<(int Exit, string Output)> RunInAnOemConsoleAsync(string[] arguments)
    {
        var command = "chcp 437 >nul & dotnet " + string.Join(' ', ((string[])[Repository.Server, .. arguments]).Select(static argument => "\"" + argument.Replace("\"", "\\\"", StringComparison.Ordinal) + "\""));
        var start = new ProcessStartInfo("cmd", "/d /s /c \"" + command + "\"") { RedirectStandardOutput = true, UseShellExecute = false, StandardOutputEncoding = System.Text.Encoding.UTF8 };

        foreach (var (name, value) in ServerProcess.IsolatedEnvironment())
            start.Environment[name] = value;

        using var process = Process.Start(start) ?? throw new InvalidOperationException("cmd did not start");
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);

        await process.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

        return (process.ExitCode, output);
    }

    private static async Task<(int Exit, string Output)> RunAsync(string[] arguments, string input, Dictionary<string, string> environment)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, StandardOutputEncoding = System.Text.Encoding.UTF8 };

        start.ArgumentList.Add(Repository.Server);

        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        start.Environment["WPF_AGENT_INSPECTOR_UPDATE"] = "0";
        start.Environment["PATH"] = FakeClaude.PathWithoutClaude();
        start.Environment["CLAUDE_CONFIG_DIR"] = Repository.IsolatedDirectory("claude-default");
        start.Environment["WPF_AGENT_INSPECTOR_HOME"] = Repository.IsolatedDirectory("home-default");

        foreach (var (name, value) in environment)
            start.Environment[name] = value;

        using var process = Process.Start(start) ?? throw new InvalidOperationException("wpf-agent-inspector did not start");

        await process.StandardInput.WriteAsync(input);
        process.StandardInput.Close();

        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

        await process.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

        return (process.ExitCode, await output + await error);
    }

    [Fact]
    public async Task Call_WithInvalidJson_AnswersAnInvalidArgumentErrorInsteadOfCrashing()
    {
        var (exit, output) = await RunAsync(["call", "list_apps", "--json", "{\\\"app\\\":1}"], string.Empty, []);

        Assert.Equal(2, exit);
        Assert.StartsWith("ERROR InvalidArgument: --json is not a JSON object", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Unhandled exception", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Call_ATextWithNonAsciiCharacters_IsWrittenAsUtf8()
    {
        const string Text = "Größe € 0.00 Выбрать";
        var (_, launched) = await RunAsync(["call", "launch", "--json", "{\"path\":" + System.Text.Json.JsonSerializer.Serialize(Repository.Sample("Net11")) + "}"], string.Empty, []);
        var app = "\"app\":\"" + AppsFixture.Pid(launched).ToString(CultureInfo.InvariantCulture) + "\"";

        try
        {
            await RunAsync(["call", "set_property", "--json", "{" + app + ",\"element\":\"#NameBox\",\"name\":\"Text\",\"value\":" + System.Text.Json.JsonSerializer.Serialize(Text) + "}"], string.Empty, []);
            var (exit, output) = await RunInAnOemConsoleAsync(["call", "get_property", "--json", "{" + app + ",\"element\":\"#NameBox\",\"name\":\"Text\"}"]);

            Assert.Equal(0, exit);
            Assert.Contains("\"" + Text + "\"", output, StringComparison.Ordinal);
        }
        finally
        {
            AppsFixture.KillQuietly(AppsFixture.Pid(launched));
        }
    }

    [Fact]
    public async Task Call_Launch_LeavesTheLaunchedAppRunningAfterTheCommandExits()
    {
        var json = "{\"path\":" + System.Text.Json.JsonSerializer.Serialize(Repository.Sample("Net11")) + "}";
        var (exit, output) = await RunAsync(["call", "launch", "--json", json], string.Empty, []);
        var processId = AppsFixture.Pid(output);

        try
        {
            Assert.Equal(0, exit);
            Assert.True(Process.TryGetProcessById(processId, out var app) && !app.HasExited, output);
        }
        finally
        {
            AppsFixture.KillQuietly(processId);
        }
    }

    [Fact]
    public async Task Call_AnswersFromItsOwnProcess_WithoutStartingAServerChild()
    {
        var trace = Path.Combine(Repository.IsolatedDirectory("trace"), "host.txt");
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["COREHOST_TRACE"] = "1", ["COREHOST_TRACEFILE"] = trace };
        var (exit, output) = await RunAsync(["call", "get_tree", "--json", "{\"app\":\"2147483646\"}"], string.Empty, environment);
        var started = (await File.ReadAllLinesAsync(trace, TestContext.Current.CancellationToken)).Count(static line => line.StartsWith("--- Invoked dotnet ", StringComparison.Ordinal));

        Assert.Equal(0, exit);
        Assert.Equal("ERROR AttachFailed: pid 2147483646 is not running\nremedy: call list_apps for the running WPF apps" + Environment.NewLine, output);
        Assert.Equal(1, started);
    }
}
