namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class InputCommandTests(WpfHost host)
{
    [Fact]
    public async Task Interact_Toggle_FlipsTheCheckBoxAndAnswersTheNewState()
    {
        var before = await host.TextAsync("get_property", ("element", "#AgreeBox"), ("name", "IsChecked"));
        var toggled = await host.TextAsync("interact", ("element", "#AgreeBox"), ("action", "toggle"));
        var after = await host.TextAsync("get_property", ("element", "#AgreeBox"), ("name", "IsChecked"));

        Assert.NotEqual(Value(before), Value(after));
        Assert.Contains("now: e", toggled, StringComparison.Ordinal);
        Assert.Contains("toggle=", toggled, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_ExpandAndCollapse_DriveTheExpander()
    {
        var expanded = await host.TextAsync("interact", ("element", "#DetailsExpander"), ("action", "expand"));
        var collapsed = await host.TextAsync("interact", ("element", "#DetailsExpander"), ("action", "collapse"));

        Assert.Contains("expand=Expanded", expanded, StringComparison.Ordinal);
        Assert.Contains("expand=Collapsed", collapsed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_SelectAListItem_SelectsIt()
    {
        var selected = await host.TextAsync("interact", ("element", "\"Beta\""), ("action", "select"));
        var index = await host.TextAsync("get_property", ("element", "#ItemsList"), ("name", "SelectedIndex"));

        Assert.Contains("selected=True", selected, StringComparison.Ordinal);
        Assert.Contains("value: 1", index, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_SetRange_MovesTheSlider()
    {
        await host.TextAsync("interact", ("element", "#VolumeSlider"), ("action", "set-range"), ("value", "60"));

        var value = await host.TextAsync("get_property", ("element", "#VolumeSlider"), ("name", "Value"));

        Assert.Contains("value: 60", value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_Patterns_ListsWhatTheControlSupports()
    {
        var patterns = await host.TextAsync("interact", ("element", "#SaveButton"), ("action", "patterns"));

        Assert.StartsWith("patterns: Invoke", patterns, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_AnUnsupportedPattern_IsRefusedNamingWhatIsSupported()
    {
        var reply = await host.SendAsync("interact", ("element", "#SaveButton"), ("action", "expand"));

        Assert.False(reply.Succeeded);
        Assert.Contains("does not support ExpandCollapse - it supports: Invoke", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendInput_Text_AppendsToTheTextBoxAndUpdatesTheBinding()
    {
        await host.TextAsync("set_property", ("element", "#NameBox"), ("name", "Text"), ("value", "Bob"));

        var typed = await host.TextAsync("send_input", ("element", "#NameBox"), ("text", " Smith"));
        var model = await host.TextAsync("get_property", ("element", "#HostWindow"), ("name", "DataContext.CustomerName"));

        Assert.StartsWith("typed 6 chars (wpf)", typed, StringComparison.Ordinal);
        Assert.Contains("value: \"Bob Smith\"", model, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendInput_ChordWithAKeyBinding_ExecutesItsCommand()
    {
        await host.TextAsync("set_property", ("element", "#NameBox"), ("name", "Text"), ("value", "Carol"));

        var pressed = await host.TextAsync("send_input", ("element", "#NameBox"), ("keys", "Ctrl+S"));
        var status = await host.TextAsync("wait_for", ("element", "#StatusText"), ("property", "Text"), ("equals", "Saved Carol"));

        Assert.Contains("executed its key binding command", pressed, StringComparison.Ordinal);
        Assert.StartsWith("satisfied after ", status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendInput_NothingToSend_IsRefused()
    {
        var reply = await host.SendAsync("send_input", ("element", "#NameBox"));

        Assert.False(reply.Succeeded);
        Assert.Contains("needs text=, keys= or click=", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WaitFor_ExistingElement_IsSatisfiedAndATimeoutReportsTheLastState()
    {
        var present = await host.TextAsync("wait_for", ("element", "#SaveButton"));
        var timeout = await host.SendAsync("wait_for", ("element", "#StatusText"), ("property", "Text"), ("equals", "never"), ("timeoutMs", "300"));
        var gone = await host.TextAsync("wait_for", ("element", "#NoSuchThing"), ("gone", "true"));

        Assert.Contains("Button #SaveButton", present, StringComparison.Ordinal);
        Assert.False(timeout.Succeeded);
        Assert.Contains("last state: e", timeout.Text, StringComparison.Ordinal);
        Assert.Contains("#NoSuchThing is gone", gone, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WaitFor_Gone_WhileTheUiThreadIsBlocked_AnswersBusyInsteadOfGone()
    {
        var deadline = WpfAgentInspector.Agent.Hosting.Ui.Deadline;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocked = host.Dispatcher.InvokeAsync(() =>
        {
            entered.SetResult();
            Thread.Sleep(1500);
        });

        await entered.Task;
        WpfAgentInspector.Agent.Hosting.Ui.Deadline = TimeSpan.FromMilliseconds(200);

        try
        {
            var reply = await host.SendAsync("wait_for", ("element", "#NoSuchThing"), ("gone", "true"), ("timeoutMs", "100"));

            Assert.False(reply.Succeeded, reply.Text);
            Assert.StartsWith("ERROR UiThreadBusy", reply.Text, StringComparison.Ordinal);
        }
        finally
        {
            WpfAgentInspector.Agent.Hosting.Ui.Deadline = deadline;
            await blocked.Task;
        }
    }

    private static string Value(string detail) => detail.Split('\n')[1];
}
