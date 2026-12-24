namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class ForceStateE2ETests(AppsFixture apps)
{
    [Theory]
    [InlineData("Net11")]
    [InlineData("Net10")]
    [InlineData("Net48")]
    public async Task Hover_TurnsTheSaveButtonYellow_UntilItIsCleared(string runtime)
    {
        try
        {
            var before = await PropertyAsync(runtime, "Foreground");
            var forced = await ForceAsync(runtime, ("state", "hover"));
            var hovered = await PropertyAsync(runtime, "Foreground");
            var cleared = await ForceAsync(runtime, ("clear", true));
            var after = await PropertyAsync(runtime, "Foreground");

            Assert.Contains("value: #FFFFFFFF", before, StringComparison.Ordinal);
            Assert.Matches(@"^forced hover on e\d+ Button #SaveButton: IsMouseOver False -> True\n  trigger IsMouseOver=True  ACTIVE -> Foreground=#FFFFFF00\n", forced);
            Assert.Contains("value: #FFFFFF00", hovered, StringComparison.Ordinal);
            Assert.Matches(@"^restored on e\d+ Button #SaveButton: IsMouseOver", cleared);
            Assert.Contains("value: #FFFFFFFF", after, StringComparison.Ordinal);
        }
        finally
        {
            await ForceAsync(runtime, ("clear", true));
        }
    }

    [Theory]
    [InlineData("Net11", "pressed", "IsPressed")]
    [InlineData("Net10", "pressed", "IsPressed")]
    [InlineData("Net48", "pressed", "IsPressed")]
    [InlineData("Net11", "focused", "IsKeyboardFocused")]
    [InlineData("Net10", "focused", "IsKeyboardFocused")]
    [InlineData("Net48", "focused", "IsKeyboardFocused")]
    public async Task PressedAndFocused_FindTheirPropertyKeyOnEveryRuntime(string runtime, string state, string property)
    {
        try
        {
            var forced = await ForceAsync(runtime, ("state", state));
            var value = await PropertyAsync(runtime, property);

            Assert.Matches(property + " (True|False) -> True", forced);
            Assert.Contains("value: True", value, StringComparison.Ordinal);
        }
        finally
        {
            await ForceAsync(runtime, ("clear", true));
        }
    }

    private Task<string> PropertyAsync(string runtime, string name) =>
        apps.CallAsync("get_property", Args.Of(("app", App(runtime)), ("element", "#SaveButton"), ("name", name)));

    private Task<string> ForceAsync(string runtime, (string Name, object? Value) argument) =>
        apps.CallAsync("force_state", Args.Of(("app", App(runtime)), ("element", "#SaveButton"), argument));

    private string App(string runtime) => (runtime switch
    {
        "Net11" => apps.Net11,
        "Net10" => apps.Net10,
        _ => apps.Net48,
    }).ToString(CultureInfo.InvariantCulture);
}
