using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class ForceStateCommandTests(WpfHost host)
{
    private const string StatedButton = """
        <Button xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Name="StatedButton" Content="Stated">
          <Button.Template>
            <ControlTemplate TargetType="Button">
              <Border x:Name="Face" Background="White">
                <VisualStateManager.VisualStateGroups>
                  <VisualStateGroup x:Name="CommonStates">
                    <VisualState x:Name="Normal" />
                    <VisualState x:Name="Hot" />
                  </VisualStateGroup>
                </VisualStateManager.VisualStateGroups>
                <ContentPresenter />
              </Border>
            </ControlTemplate>
          </Button.Template>
        </Button>
        """;

    [Fact]
    public async Task Hover_FiresTheStyleTrigger_AndClearPutsTheForegroundBack()
    {
        var forced = await host.TextAsync("force_state", ("element", "#SaveButton"), ("state", "hover"));
        var hovered = await host.TextAsync("get_property", ("element", "#SaveButton"), ("name", "Foreground"));
        var cleared = await host.TextAsync("force_state", ("element", "#SaveButton"), ("clear", "true"));
        var restored = await host.TextAsync("get_property", ("element", "#SaveButton"), ("name", "Foreground"));

        Assert.Matches(@"^forced hover on e\d+ Button #SaveButton: IsMouseOver False -> True\n  trigger IsMouseOver=True  ACTIVE -> Foreground=#FFFFFF00\n", forced);
        Assert.Contains("value: #FFFFFF00", hovered, StringComparison.Ordinal);
        Assert.Matches(@"^restored on e\d+ Button #SaveButton: IsMouseOver$", cleared);
        Assert.Contains("value: #FFFFFFFF", restored, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoState_ListsTheStatesTheTriggersTest()
    {
        var listed = await host.TextAsync("force_state", ("element", "#SaveButton"));

        Assert.Matches(@"^e\d+ Button #SaveButton\nstates its triggers test: hover", listed);
    }

    [Fact]
    public Task VisualState_IsEntered_AndClearReturnsToThePreviousOne() => WithAsync(CreateStated, async button =>
    {
        var listed = await host.TextAsync("force_state", ("element", "#StatedButton"));
        var forced = await host.TextAsync("force_state", ("element", "#StatedButton"), ("state", "Hot"));
        var during = await host.RunAsync(() => CurrentState(button));
        var cleared = await host.TextAsync("force_state", ("element", "#StatedButton"), ("clear", "true"));
        var after = await host.RunAsync(() => CurrentState(button));

        Assert.Contains("\nvisual states CommonStates: Normal (current), Hot\n", listed, StringComparison.Ordinal);
        Assert.Contains(": CommonStates Normal -> Hot\n", forced, StringComparison.Ordinal);
        Assert.Equal("Hot", during);
        Assert.EndsWith(": CommonStates -> Normal", cleared, StringComparison.Ordinal);
        Assert.Equal("Normal", after);
    });

    [Fact]
    public Task Disabled_IsForced_AndClearKeepsTheBindingAlive() => WithAsync(static () => new Button { Name = "BoundButton", Tag = true }, async button =>
    {
        await host.RunAsync(() => button.SetBinding(UIElement.IsEnabledProperty, new Binding(nameof(FrameworkElement.Tag)) { RelativeSource = RelativeSource.Self }));

        var forced = await host.TextAsync("force_state", ("element", "#BoundButton"), ("state", "disabled"));
        var during = await host.RunAsync(() => button.IsEnabled);

        await host.TextAsync("force_state", ("element", "#BoundButton"), ("clear", "true"));

        var after = await host.RunAsync(() => button.IsEnabled);
        var rebound = await host.RunAsync(() =>
        {
            button.Tag = false;

            return button.IsEnabled;
        });

        Assert.Contains(": IsEnabled True -> False", forced, StringComparison.Ordinal);
        Assert.False(during);
        Assert.True(after);
        Assert.False(rebound);
    });

    [Fact]
    public Task Focused_SetsTheFocusProperties_WithoutMovingTheKeyboardFocus() => WithAsync(static () => new Button { Name = "FocusButton" }, async button =>
    {
        var forced = await host.TextAsync("force_state", ("element", "#FocusButton"), ("state", "focused"));
        var moved = await host.RunAsync(() => ReferenceEquals(Keyboard.FocusedElement, button));
        var cleared = await host.TextAsync("force_state", ("element", "#FocusButton"), ("clear", "true"));
        var focused = await host.RunAsync(() => (bool)button.GetValue(UIElement.IsKeyboardFocusedProperty));

        Assert.Contains(": IsFocused False -> True, IsKeyboardFocusWithin False -> True, IsKeyboardFocused False -> True", forced, StringComparison.Ordinal);
        Assert.False(moved);
        Assert.EndsWith(": IsKeyboardFocused, IsKeyboardFocusWithin, IsFocused", cleared, StringComparison.Ordinal);
        Assert.False(focused);
    });

    [Fact]
    public async Task UnsupportedRequests_AnswerWhatCanBeForced()
    {
        var unknown = await host.TextAsync("force_state", ("element", "#SaveButton"), ("state", "glowing"));
        var pressed = await host.TextAsync("force_state", ("element", "#StatusText"), ("state", "pressed"));
        var both = await host.TextAsync("force_state", ("element", "#SaveButton"), ("state", "hover"), ("clear", "true"));
        var nothing = await host.TextAsync("force_state", ("element", "#AgreeBox"), ("clear", "true"));

        Assert.StartsWith("ERROR InvalidArgument: 'glowing' is not one of hover, pressed, focused, disabled", unknown, StringComparison.Ordinal);
        Assert.Matches(@"^ERROR Unsupported: e\d+ TextBlock #StatusText has no IsPressed property", pressed);
        Assert.StartsWith("ERROR OperationFailed: pass state= or clear=true, not both", both, StringComparison.Ordinal);
        Assert.Matches(@"^0 forced states on e\d+ CheckBox #AgreeBox", nothing);
    }

    private static Button CreateStated() => (Button)XamlReader.Parse(StatedButton);

    private static string? CurrentState(Button button) =>
        VisualStateManager.GetVisualStateGroups((FrameworkElement)VisualTreeHelper.GetChild(button, 0)).OfType<VisualStateGroup>().Single().CurrentState?.Name;

    private async Task WithAsync(Func<Button> create, Func<Button, Task> verify)
    {
        var button = await host.RunAsync(() => Attach(create()));

        try
        {
            await verify(button);
        }
        finally
        {
            await host.RunAsync(() => Detach(button));
        }
    }

    private Button Attach(Button button)
    {
        ((StackPanel)host.Window.Content).Children.Add(button);
        button.UpdateLayout();
        VisualStateManager.GoToState(button, "Normal", false);

        return button;
    }

    private bool Detach(Button button)
    {
        ((StackPanel)host.Window.Content).Children.Remove(button);

        return true;
    }
}
