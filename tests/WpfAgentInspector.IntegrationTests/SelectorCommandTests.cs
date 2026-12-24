using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class SelectorCommandTests(WpfHost host)
{
    [Fact]
    public async Task StableSelector_PrefersAutomationId_ThenName_ThenText_ThenTheIndexedType() =>
        await WithAsync(
            static () => [Identified(new Button { Name = "StableNamed" }, "StableId"), new Button { Name = "StableNamed" }, new Button { Content = "Stable text" }, new TextBox { Text = "typed" }],
            async ids =>
            {
                Assert.Equal("plain\n@StableId", await StableAsync(ids[0]));
                Assert.Matches(@"^plain\nButton\[\d+\]$", await StableAsync(ids[1]));
                Assert.Equal("plain\n\"Stable text\"", await StableAsync(ids[2]));
                Assert.Matches(@"^plain\nTextBox\[\d+\]$", await StableAsync(ids[3]));
                Assert.StartsWith("PASS " + ids[3] + " TextBox", await host.TextAsync("assert", ("element", (await StableAsync(ids[3])).Split('\n')[1])), StringComparison.Ordinal);
                Assert.Equal("plain\n#SaveButton", await StableAsync("#SaveButton"));
            });

    [Fact]
    public async Task StableSelector_APasswordBoxOrItsContainer_IsSecret() =>
        await WithAsync(
            static () => [new PasswordBox { Name = "StablePassword" }, new StackPanel { Children = { new PasswordBox() } }, new TextBox { Name = "StablePlain" }],
            async ids =>
            {
                Assert.Equal("secret\n#StablePassword", await StableAsync(ids[0]));
                Assert.StartsWith("secret\n", await StableAsync(ids[1]), StringComparison.Ordinal);
                Assert.Equal("plain\n#StablePlain", await StableAsync(ids[2]));
            });

    [Fact]
    public async Task StableSelector_WithoutAnElement_JudgesTheFocusedOne() =>
        await WithAsync(
            static () => [new PasswordBox { Name = "FocusedPassword" }, new TextBox { Name = "FocusedPlain" }],
            async ids =>
            {
                await host.TextAsync("set_focus", ("element", ids[0]));
                var password = await host.TextAsync("stable_selector");
                await host.TextAsync("set_focus", ("element", ids[1]));
                var plain = await host.TextAsync("stable_selector");

                Assert.Equal("secret\n", password);
                Assert.Equal("plain\n", plain);
            });

    [Fact]
    public async Task StableSelector_AnElementOutsideEveryWindow_HasNone()
    {
        var detached = await host.RunAsync(static () => new Button { Name = "NeverShown" });

        Assert.Equal("plain\n", await StableAsync(Handles.Label(detached)));
    }

    private Task<string> StableAsync(string element) => host.TextAsync("stable_selector", ("element", element));

    private async Task WithAsync(Func<UIElement[]> create, Func<string[], Task> check)
    {
        var row = await host.RunAsync(() => Show(create()));

        try
        {
            await check(await host.RunAsync(() => row.Children.Cast<object>().Select(Handles.Label).ToArray()));
        }
        finally
        {
            await host.RunAsync(() => Remove(row));
        }
    }

    private StackPanel Show(UIElement[] elements)
    {
        var row = new StackPanel();

        foreach (var element in elements)
            row.Children.Add(element);

        Panel().Children.Add(row);
        host.Window.UpdateLayout();

        return row;
    }

    private bool Remove(StackPanel row)
    {
        Keyboard.ClearFocus();
        FocusManager.SetFocusedElement(host.Window, null);
        Panel().Children.Remove(row);

        return true;
    }

    private StackPanel Panel() => (StackPanel)LogicalTreeHelper.FindLogicalNode(host.Window, "Panel");

    private static Button Identified(Button button, string automationId)
    {
        AutomationProperties.SetAutomationId(button, automationId);

        return button;
    }
}
