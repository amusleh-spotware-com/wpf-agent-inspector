using System.Diagnostics;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class AttachE2ETests(AppsFixture apps)
{
    private async Task<string> WaitUntilAgentStoppedAsync(string app)
    {
        var listing = string.Empty;

        for (var attempt = 0; attempt < 50; attempt++)
        {
            listing = await apps.CallAsync("list_apps", Args.Of());

            if (!listing.Split('\n').Any(line => line.StartsWith(app + " ", StringComparison.Ordinal) && line.EndsWith("agent running", StringComparison.Ordinal)))
                return listing;

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        return listing;
    }

    [Fact]
    public void Launch_ADotNet11App_LoadsTheAgentThroughTheStartupHook()
    {
        Assert.StartsWith("launched ", apps.LaunchAnswer, StringComparison.Ordinal);
        Assert.Contains("(startup hook (.NET 11.", apps.LaunchAnswer, StringComparison.Ordinal);
        Assert.Contains("mode=startup-hook", apps.LaunchAnswer, StringComparison.Ordinal);
        Assert.Contains("MainWindow #Root", apps.LaunchAnswer, StringComparison.Ordinal);
    }

    [Fact]
    public void Attach_ADotNet10App_InjectsTheNet8Agent()
    {
        Assert.Contains("(injected the agent into .NET 10.", apps.AttachNet10Answer, StringComparison.Ordinal);
        Assert.Contains("runtime=.NET 10.", apps.AttachNet10Answer, StringComparison.Ordinal);
        Assert.Contains("MainWindow #Root", apps.AttachNet10Answer, StringComparison.Ordinal);
    }

    [Fact]
    public void Attach_ADotNetFrameworkApp_InjectsTheNet462Agent()
    {
        Assert.Contains("(injected the agent into .NET Framework", apps.AttachNet48Answer, StringComparison.Ordinal);
        Assert.Contains("runtime=.NET Framework 4.x", apps.AttachNet48Answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListApps_ShowsEveryAttachedSample()
    {
        var listing = await apps.CallAsync("list_apps", Args.Of());

        foreach (var processId in new[] { apps.Net11, apps.Net10, apps.Net48 })
            Assert.Matches(processId.ToString(CultureInfo.InvariantCulture) + @" WpfAgentInspector\.Sample\.Net\d+ .*  attached", listing);
    }

    [Fact]
    public async Task AppSelector_ByProcessName_ResolvesTheApp()
    {
        var info = await apps.CallAsync("app_info", Args.Of(("app", "WpfAgentInspector.Sample.Net48")));

        Assert.StartsWith("pid=" + apps.Net48.ToString(CultureInfo.InvariantCulture), info, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppSelector_UnknownApp_IsRefusedListingTheRunningApps()
    {
        var answer = await apps.CallAsync("get_tree", Args.Of(("app", "NoSuchApp")));

        Assert.StartsWith("ERROR AppNotFound", answer, StringComparison.Ordinal);
        Assert.Contains("WpfAgentInspector.Sample.Net11", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppSelector_OmittedWithSeveralAppsAttached_IsRefusedAsAmbiguous()
    {
        var answer = await apps.CallAsync("get_tree", Args.Of());

        Assert.StartsWith("ERROR AmbiguousApp", answer, StringComparison.Ordinal);
        Assert.Contains("remedy:", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SecondUiThread_IsInspectedThroughItsOwnDispatcher()
    {
        var waited = await apps.Net11Async("wait_for", Args.Of(("element", "#SecondText"), ("timeoutMs", 20000)));
        var info = await apps.Net11Async("app_info", Args.Of());
        var text = await apps.Net11Async("get_property", Args.Of(("element", "#SecondText"), ("name", "Text")));

        Assert.StartsWith("satisfied after ", waited, StringComparison.Ordinal);
        Assert.Contains("on 2 UI threads", info, StringComparison.Ordinal);
        Assert.Contains("value: \"On another UI thread\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detach_StopAgent_ThenAttach_StartsTheAgentAgain()
    {
        var launched = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11"))));
        var app = AppsFixture.Pid(launched).ToString(CultureInfo.InvariantCulture);

        try
        {
            var stopped = await apps.CallAsync("detach", Args.Of(("app", app), ("stopAgent", true)));
            var listed = await WaitUntilAgentStoppedAsync(app);
            var attached = await apps.CallAsync("attach", Args.Of(("app", app)));

            Assert.Contains("agent stopped listening", stopped, StringComparison.Ordinal);
            Assert.DoesNotContain(listed.Split('\n'), line => line.StartsWith(app + " ", StringComparison.Ordinal) && line.EndsWith("agent running", StringComparison.Ordinal));
            Assert.Contains("(injected the agent into .NET 11.", attached, StringComparison.Ordinal);
            Assert.Contains("MainWindow #Root", attached, StringComparison.Ordinal);
        }
        finally
        {
            AppsFixture.KillQuietly(int.Parse(app, CultureInfo.InvariantCulture));
        }
    }

    [Fact]
    public async Task Attach_A32BitFrameworkApp_InjectsTheX86Bootstrap()
    {
        using var process = Process.Start(new ProcessStartInfo(Repository.Sample("Net48X86")) { UseShellExecute = false }) ?? throw new InvalidOperationException("the x86 sample did not start");

        try
        {
            process.WaitForInputIdle(30_000);

            var app = process.Id.ToString(CultureInfo.InvariantCulture);
            var attached = await apps.CallAsync("attach", Args.Of(("app", app)));
            var shown = await apps.CallAsync("wait_for", Args.Of(("app", app), ("element", "#ButtonRow"), ("timeoutMs", 30000)));
            var tree = await apps.CallAsync("get_tree", Args.Of(("app", app), ("element", "#ButtonRow")));

            Assert.StartsWith("satisfied after ", shown, StringComparison.Ordinal);

            Assert.Contains("(injected the agent into .NET Framework win-x86)", attached, StringComparison.Ordinal);
            Assert.Contains("Button #SaveButton \"Save\"", tree, StringComparison.Ordinal);
        }
        finally
        {
            AppsFixture.KillQuietly(process.Id);
        }
    }

    [Fact]
    public async Task Attach_ANonWpfDotNetProcessByPid_IsRefusedAndTheProcessSurvives()
    {
        await using var console = await ServerProcess.StartAsync(ServerProcess.IsolatedEnvironment(), TestContext.Current.CancellationToken);
        var target = console.ProcessId.ToString(CultureInfo.InvariantCulture);
        var answer = await apps.CallAsync("attach", Args.Of(("app", target)));
        var stillAnswering = await console.CallAsync("list_apps", Args.Of(), TestContext.Current.CancellationToken);

        Assert.StartsWith("ERROR NotWpf", answer, StringComparison.Ordinal);
        Assert.Contains("remedy:", answer, StringComparison.Ordinal);
        Assert.Contains("WPF apps", stillAnswering, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detach_WithKill_EndsALaunchedApp()
    {
        var launched = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11"))));
        var processId = AppsFixture.Pid(launched);

        try
        {
            var detached = await apps.CallAsync("detach", Args.Of(("app", processId.ToString(CultureInfo.InvariantCulture)), ("kill", true)));

            Assert.StartsWith("detached and killed " + processId.ToString(CultureInfo.InvariantCulture), detached, StringComparison.Ordinal);
            Assert.False(Process.TryGetProcessById(processId, out var survivor) && !survivor.HasExited);
        }
        finally
        {
            AppsFixture.KillQuietly(processId);
        }
    }

    [Fact]
    public async Task Interact_ThatOpensAMessageBox_AnswersAtOnce_AndDialogsListsAndAnswersIt()
    {
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11"))));
        var app = AppsFixture.Pid(answer).ToString(CultureInfo.InvariantCulture);

        try
        {
            var clock = Stopwatch.StartNew();
            var clicked = await apps.CallAsync("interact", Args.Of(("app", app), ("element", "#DiscardButton")));
            var listed = await apps.CallAsync("dialogs", Args.Of(("app", app)));
            var answered = await apps.CallAsync("dialogs", Args.Of(("app", app), ("action", "click"), ("button", "No")));
            var result = await apps.CallAsync("wait_for", Args.Of(("app", app), ("element", "#DiscardButton"), ("property", "Content"), ("equals", "Answered No")));

            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(8), "interact waited for the modal dialog instead of reporting it");
            Assert.Contains("opened a modal dialog", clicked, StringComparison.Ordinal);
            Assert.Contains("\"Confirm\"", listed, StringComparison.Ordinal);
            Assert.Contains("text: Discard the changes?", listed, StringComparison.Ordinal);
            Assert.Contains("buttons: Yes, No", listed, StringComparison.Ordinal);
            Assert.StartsWith("clicked No in \"Confirm\"", answered, StringComparison.Ordinal);
            Assert.StartsWith("satisfied", result, StringComparison.Ordinal);
        }
        finally
        {
            AppsFixture.KillQuietly(int.Parse(app, CultureInfo.InvariantCulture));
        }
    }

    [Fact]
    public async Task Launch_WhoseAgentAnswersHelloAfterTheHandshakeDeadline_StillLaunchesWithinTimeoutSeconds()
    {
        var environment = new Dictionary<string, string>(ServerProcess.IsolatedEnvironment(), StringComparer.Ordinal) { ["WPF_AGENT_INSPECTOR_FAULT_SLOW_HELLO_MS"] = "13000" };
        await using var server = await ServerProcess.StartAsync(environment, TestContext.Current.CancellationToken);
        var answer = await server.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("timeoutSeconds", 60)), TestContext.Current.CancellationToken);

        try
        {
            Assert.StartsWith("launched ", answer, StringComparison.Ordinal);
        }
        finally
        {
            AppsFixture.KillQuietly(AppsFixture.Pid(answer));
        }
    }

    [Fact]
    public async Task Launch_AnAppThatLogsAndExitsZeroThenRelaunchesLate_FollowsIt()
    {
        var existing = SampleProcessIds();
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("args", new[] { "--relaunch-late-logged" }), ("timeoutSeconds", 60)));

        try
        {
            Assert.StartsWith("launched ", answer, StringComparison.Ordinal);
            Assert.Contains(" exited with exit code 0", answer.Split('\n')[0], StringComparison.Ordinal);
        }
        finally
        {
            foreach (var started in SampleProcessIds().Except(existing))
                AppsFixture.KillQuietly(started);
        }
    }

    [Fact]
    public async Task Dialogs_OnASaveFileDialog_TypesTheFileNameAndPressesSave()
    {
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11"))));
        var app = AppsFixture.Pid(answer).ToString(CultureInfo.InvariantCulture);
        var file = Path.Combine(Repository.IsolatedDirectory("save"), "chosen.txt");

        try
        {
            await apps.CallAsync("interact", Args.Of(("app", app), ("element", "#SaveAsButton")));
            var listed = await WaitForDialogAsync(app, "Save");
            var layout = string.Join("\n", WpfAgentInspector.Server.Dialogs.NativeDialogs.ShownBy(int.Parse(app, CultureInfo.InvariantCulture)).SelectMany(static dialog => WpfAgentInspector.Server.Native.DialogScan.Children(dialog.Handle)).Where(static child => child.ClassName is "Edit" or "ComboBox" or "ComboBoxEx32").Select(static child => child.ClassName + " id=" + WpfAgentInspector.Server.Native.Win32.GetDlgCtrlID(child.Handle).ToString(CultureInfo.InvariantCulture) + " parent=" + WpfAgentInspector.Server.Native.DialogScan.ClassOf(WpfAgentInspector.Server.Native.Win32.GetParent(child.Handle)) + " text=\"" + child.Text + "\""));
            var clicked = await apps.CallAsync("dialogs", Args.Of(("app", app), ("title", "Save"), ("action", "click"), ("button", "Save"), ("input", file)));
            var result = await apps.CallAsync("wait_for", Args.Of(("app", app), ("element", "#SaveAsButton"), ("property", "Content"), ("equals", "Saved " + file), ("timeoutMs", 10000)));

            var seen = "listed:\n" + listed + "\nedit layout:\n" + layout + "\nclicked: " + clicked + "\nafter: " + await apps.CallAsync("get_property", Args.Of(("app", app), ("element", "#SaveAsButton"), ("name", "Content"))) + "\ndialogs now:\n" + await apps.CallAsync("dialogs", Args.Of(("app", app)));

            Assert.True(listed.Contains("input: \"", StringComparison.Ordinal), seen);
            Assert.True(clicked.StartsWith("clicked Save in ", StringComparison.Ordinal), seen);
            Assert.True(result.StartsWith("satisfied", StringComparison.Ordinal), seen);
        }
        finally
        {
            AppsFixture.KillQuietly(int.Parse(app, CultureInfo.InvariantCulture));
        }
    }

    private async Task<string> WaitForDialogAsync(string app, string title)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
        var listed = string.Empty;

        while (DateTime.UtcNow < deadline && !listed.Contains(title, StringComparison.Ordinal))
        {
            listed = await apps.CallAsync("dialogs", Args.Of(("app", app), ("title", title)));
            await Task.Delay(200, TestContext.Current.CancellationToken);
        }

        return listed;
    }

    [Fact]
    public async Task Detach_CloseOrKillWithoutApp_IsRefusedAndEndsNothing()
    {
        var refused = await apps.CallAsync("detach", Args.Of(("kill", true)));

        Assert.StartsWith("ERROR InvalidArgument: detach close=true or kill=true needs app=", refused, StringComparison.Ordinal);
        Assert.True(Process.TryGetProcessById(apps.Net11, out var running) && !running.HasExited);
    }

    [Fact]
    public async Task GetXaml_OfAnElementInALaunchedApp_NamesItsXamlFileLineAndColumn()
    {
        var xaml = File.ReadAllLines(Path.Combine(Repository.Root, "samples", "Shared", "MainWindow.xaml"));
        var line = Array.FindIndex(xaml, static text => text.Contains("x:Name=\"SaveButton\"", StringComparison.Ordinal)) + 1;
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11"))));
        var processId = AppsFixture.Pid(answer);

        try
        {
            var element = await apps.CallAsync("get_xaml", Args.Of(("app", processId.ToString(CultureInfo.InvariantCulture)), ("element", "#SaveButton")));

            if (Repository.Configuration is "Debug")
                Assert.Matches(@"(?i)\nsource: mainwindow\.xaml:" + line.ToString(CultureInfo.InvariantCulture) + @":\d+ in WpfAgentInspector\.Sample\.Net11\n", element);
            else
                Assert.Contains("\nsource: unknown - start the app with launch, which records XAML positions, and build it in Debug\n", element, StringComparison.Ordinal);
        }
        finally
        {
            AppsFixture.KillQuietly(processId);
        }
    }

    [Fact]
    public async Task Launch_AnAppThatExitsDuringStartup_ReportsItsExitCodeAndLastOutput()
    {
        var clock = Stopwatch.StartNew();
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("args", new[] { "--fail-startup" })));

        Assert.StartsWith("ERROR AppExited:", answer, StringComparison.Ordinal);
        Assert.Contains("exit code 3", answer, StringComparison.Ordinal);
        Assert.Contains("simulated startup failure", answer, StringComparison.Ordinal);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), "a startup failure took " + clock.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture) + " s to report");
    }

    [Fact]
    public async Task Launch_WithAnEmptyPath_IsRefusedWithARemedy()
    {
        var answer = await apps.CallAsync("launch", Args.Of(("path", string.Empty)));

        Assert.StartsWith("ERROR LaunchFailed: path is empty", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Launch_AnAppWhoseSuccessorStartsOnlyAfterTheFirstProcessExited_FollowsIt()
    {
        var existing = SampleProcessIds();
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11").Replace('\\', '/')), ("args", new[] { "--relaunch-late" }), ("timeoutSeconds", 60)));

        try
        {
            Assert.StartsWith("launched ", answer, StringComparison.Ordinal);
            Assert.Contains(" exited with exit code 1", answer.Split('\n')[0], StringComparison.Ordinal);
            Assert.Contains("MainWindow #Root", answer, StringComparison.Ordinal);
        }
        finally
        {
            foreach (var started in SampleProcessIds().Except(existing))
                AppsFixture.KillQuietly(started);
        }
    }

    [Fact]
    public async Task Launch_AnAppWhoseFirstProcessLingersAfterRelaunching_FollowsTheNewProcess()
    {
        var existing = SampleProcessIds();
        var clock = Stopwatch.StartNew();
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("args", new[] { "--relaunch-linger" }), ("timeoutSeconds", 60)));

        try
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(25), "launch waited " + clock.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture) + " s for the first process to exit instead of following its successor");
            Assert.StartsWith("launched ", answer, StringComparison.Ordinal);
            Assert.Contains("relaunched itself: pid ", answer.Split('\n')[0], StringComparison.Ordinal);
            Assert.Contains("MainWindow #Root", answer, StringComparison.Ordinal);
        }
        finally
        {
            foreach (var started in SampleProcessIds().Except(existing))
                AppsFixture.KillQuietly(started);
        }
    }

    private static List<int> SampleProcessIds()
    {
        var processes = Process.GetProcessesByName("WpfAgentInspector.Sample.Net11");
        var ids = processes.Select(static process => process.Id).ToList();

        foreach (var process in processes)
            process.Dispose();

        return ids;
    }

    [Fact]
    public async Task Launch_AnAppThatRelaunchesItself_FollowsTheNewProcessAndAttachesToIt()
    {
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("args", new[] { "--relaunch" })));
        var processId = AppsFixture.Pid(answer);

        try
        {
            Assert.StartsWith("launched ", answer, StringComparison.Ordinal);
            Assert.Equal(2, answer.Split("relaunched itself: pid ").Length);
            Assert.Contains(" exited with exit code 1", answer.Split('\n')[0], StringComparison.Ordinal);
            Assert.Contains("MainWindow #Root", answer, StringComparison.Ordinal);
        }
        finally
        {
            AppsFixture.KillQuietly(processId);
        }
    }
}
