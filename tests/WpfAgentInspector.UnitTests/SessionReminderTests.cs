using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using WpfAgentInspector.Server.Guard;
using WpfAgentInspector.Server.Install;

namespace WpfAgentInspector.UnitTests;

public sealed class SessionReminderTests
{
    private const string Build = "mcp__terse-sharp__build";
    private const string EditText = "mcp__terse-sharp__edit_text";
    private const string ViewEdit = """{"edits":[{"path":"Views/MainWindow.xaml"}]}""";

    private readonly string root = Directory.CreateTempSubdirectory("wpf-agent-inspector-reminder-").FullName;

    private string View => Path.Combine(root, "Views", "MainWindow.xaml");

    private string Hooks => Path.Combine(root, "hooks");

    private SessionMemory Memory => SessionMemory.Named("s-1", Hooks);

    [Fact]
    public async Task TheFirstBuildAfterAViewEdit_NamesTheViewAndTheExeBuiltAfterIt_Once()
    {
        var app = await CreateAppAsync("App", builtAfterEdit: true);

        Assert.Equal(string.Empty, await PostAsync(Build, "{}"));
        Assert.Equal(string.Empty, await PostAsync(EditText, ViewEdit));
        Assert.StartsWith("WPF UI changed: " + Path.Combine("Views", "MainWindow.xaml") + ". Check it in the running app with the wpf-agent-inspector tools: launch path=" + app + " (built after that edit), then find_elements", await PostAsync(Build, "{}"), StringComparison.Ordinal);
        Assert.Equal(string.Empty, await PostAsync(Build, "{}"));
    }

    [Fact]
    public async Task AnExeOlderThanTheEdit_IsNotNamed()
    {
        await CreateAppAsync("App", builtAfterEdit: false);
        await PostAsync(EditText, ViewEdit);

        Assert.Contains("launch path=<built exe> (no exe built after that edit was found), then", await PostAsync(Build, "{}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASecondEditWithinTenMinutes_StaysPendingUntilTheyPass()
    {
        await CreateAppAsync("App", builtAfterEdit: true);
        await PostAsync(EditText, ViewEdit);
        await PostAsync(Build, "{}");
        await PostAsync(EditText, ViewEdit);

        Assert.Equal(string.Empty, await PostAsync(Build, "{}"));

        File.SetLastWriteTimeUtc(Path.Combine(Memory.Folder, "reminded"), TimeProvider.System.GetUtcNow().UtcDateTime.AddMinutes(-11));

        Assert.StartsWith("WPF UI changed: ", await PostAsync(Build, "{}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnInspectorLaunchAfterTheEdit_MakesTheReminderPointless()
    {
        await CreateAppAsync("App", builtAfterEdit: true);
        await PostAsync(EditText, ViewEdit);
        await PostAsync("mcp__wpf-agent-inspector__launch", "{}");

        Assert.Equal(string.Empty, await PostAsync(Build, "{}"));
    }

    [Fact]
    public async Task AnEditThatLeftTheFileUntouched_IsNotRemembered()
    {
        await CreateAppAsync("App", builtAfterEdit: true);
        File.SetLastWriteTimeUtc(View, TimeProvider.System.GetUtcNow().UtcDateTime.AddHours(-1));
        await PostAsync(EditText, ViewEdit);

        Assert.Equal(string.Empty, await PostAsync(Build, "{}"));
    }

    [Fact]
    public async Task AnEditOfAViewThatDoesNotExist_IsNotRemembered()
    {
        await CreateAppAsync("App", builtAfterEdit: true);
        await PostAsync(EditText, """{"path":"Views/NoSuchView.xaml"}""");

        Assert.Equal(string.Empty, await PostAsync(Build, "{}"));
    }

    [Fact]
    public async Task BuiltApp_ReadsTheAssemblyNameOfTheProject()
    {
        var app = await CreateAppAsync("Shell", builtAfterEdit: true);

        Assert.Equal(app, await BuiltApp.FindAsync(View, TestContext.Current.CancellationToken));
        Assert.EndsWith("Shell.exe", app, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Memory_SurvivesABrokenFile_AnUnsafeId_AndDropsSessionsOlderThanAWeek()
    {
        var old = Directory.CreateDirectory(Path.Combine(Hooks, "old"));

        old.LastWriteTimeUtc = TimeProvider.System.GetUtcNow().UtcDateTime.AddDays(-8);
        await Memory.RememberAsync("\u0001broken", TestContext.Current.CancellationToken);

        Assert.Null(await Memory.PendingAsync(TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(old.FullName));
        Assert.Equal(Path.Combine(Hooks, "default"), SessionMemory.Named("../..", Hooks).Folder);
    }

    [Theory]
    [InlineData("mcp__terse-sharp__build", true)]
    [InlineData("mcp__terse-sharp__edit_text", true)]
    [InlineData("mcp__wpf-agent-inspector-vm__launch", true)]
    [InlineData("mcp__wpf-agent-inspector__get_tree", false)]
    [InlineData("mcp__terse-sharp__run_tests", false)]
    public void TheRegisteredMatcher_StartsTheHookOnlyForCallsItCanUse(string tool, bool matched)
    {
        using var settings = JsonDocument.Parse(GuardHooks.Installed([], strict: false).ToJsonString());
        var matcher = settings.RootElement.GetProperty("hooks").GetProperty("PostToolUse")[0].GetProperty("matcher").GetString() ?? string.Empty;

        Assert.Equal(matched, Regex.IsMatch(tool, matcher));
    }

    private async Task<string> PostAsync(string tool, string input)
    {
        var payload = HookPayload.Parse("{\"tool_name\":\"" + tool + "\",\"tool_input\":" + input + ",\"cwd\":" + JsonSerializer.Serialize(root) + "}");

        return (await SessionReminder.DecideAsync(payload, Memory, TestContext.Current.CancellationToken)).Text;
    }

    private async Task<string> CreateAppAsync(string name, bool builtAfterEdit)
    {
        var edited = TimeProvider.System.GetUtcNow().UtcDateTime.AddMinutes(-1);
        var app = Path.Combine(root, "bin", "Debug", "net11.0-windows", name + ".exe");

        await WriteAsync(Path.Combine(root, "App.slnx"), "<Solution />", edited);
        await WriteAsync(Path.Combine(root, "App.csproj"), "<Project><PropertyGroup><UseWPF>true</UseWPF><AssemblyName>" + name + "</AssemblyName></PropertyGroup></Project>", edited);
        await WriteAsync(View, "<Window />", edited);
        await WriteAsync(app, string.Empty, edited.AddDays(-1));
        await WriteAsync(Path.ChangeExtension(app, ".dll"), string.Empty, edited.AddSeconds(builtAfterEdit ? 30 : -30));

        return app;
    }

    private static async Task WriteAsync(string path, string text, DateTime writtenUtc)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? path);
        await File.WriteAllTextAsync(path, text, TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(path, writtenUtc);
    }
}
