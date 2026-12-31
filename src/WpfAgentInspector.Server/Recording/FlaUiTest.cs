namespace WpfAgentInspector.Server.Recording;

internal static class FlaUiTest
{
    private const string LineStart = "\n        ";

    public static string Render(string className, string executable, IReadOnlyList<RecordedStep> steps) =>
        $$"""
        // Recorded with WpfAgentInspector. Needs the packages xunit.v3 and FlaUI.UIA3 and a net8.0-windows or later target.
        // The app is started without arguments. A step FlaUI cannot express skips the test at that step: replace the line by hand.
        using System;
        using System.Linq;
        using FlaUI.Core.AutomationElements;
        using FlaUI.Core.Conditions;
        using FlaUI.Core.Definitions;
        using FlaUI.Core.Input;
        using FlaUI.Core.Tools;
        using FlaUI.Core.WindowsAPI;
        using FlaUI.UIA3;
        using Xunit;

        public sealed class {{className}} : IDisposable
        {
            private readonly UIA3Automation automation = new();
            private readonly FlaUI.Core.Application application = FlaUI.Core.Application.Launch({{FlaUiSelector.Literal(executable)}});

            [Fact]
            public void RecordedSteps_StillPass()
            {{{string.Concat(steps.Index().Select(static entry => Line(entry.Index + 1, entry.Item)))}}
            }

            public void Dispose()
            {
                application.Kill();
                application.Dispose();
                automation.Dispose();
            }

            private AutomationElement? Look(Func<ConditionFactory, ConditionBase> by) =>
                automation.GetDesktop().FindAllChildren(cf => cf.ByProcessId(application.ProcessId))
                    .Select(window => window.FindFirst(TreeScope.Subtree, by(automation.ConditionFactory)))
                    .FirstOrDefault(found => found is not null);

            private AutomationElement Find(Func<ConditionFactory, ConditionBase> by) =>
                Retry.WhileNull(() => Look(by), TimeSpan.FromSeconds(10)).Result ?? throw new InvalidOperationException("no element matches " + by(automation.ConditionFactory));

            private static void Check(Func<bool> condition, string step, int timeoutMs) =>
                Assert.True(Retry.WhileFalse(condition, TimeSpan.FromMilliseconds(timeoutMs)).Result, step);

            private static string Text(AutomationElement element) =>
                element.Patterns.Value.TryGetPattern(out var value) ? value.Value.Value : element.Name;

            private static void Enter(AutomationElement element, string text)
            {
                element.Focus();
                Keyboard.Type(VirtualKeyShort.END);
                Keyboard.Type(text);
                Wait.UntilInputIsProcessed();
            }

            private static void Click(AutomationElement element)
            {
                if (element.Patterns.Invoke.TryGetPattern(out var invoke))
                    invoke.Invoke();
                else if (element.Patterns.Toggle.TryGetPattern(out var toggle))
                    toggle.Toggle();
                else if (element.Patterns.SelectionItem.TryGetPattern(out var item))
                    item.Select();
                else if (element.Patterns.ExpandCollapse.Pattern.ExpandCollapseState.Value == ExpandCollapseState.Expanded)
                    element.Patterns.ExpandCollapse.Pattern.Collapse();
                else
                    element.Patterns.ExpandCollapse.Pattern.Expand();
            }
        }

        """.ReplaceLineEndings("\n");

    public static string ClassName(string app)
    {
        var letters = string.Concat(app.Where(char.IsAsciiLetterOrDigit));

        return (letters is [>= '0' and <= '9', ..] or [] ? "App" + letters : letters) + "RecordedTest";
    }

    private static string Line(int number, RecordedStep step) =>
        LineStart + "// " + number.ToString(CultureInfo.InvariantCulture) + " " + step.Render() + LineStart + (FlaUiStep.Statement(step) ?? Skipped(number, step));

    private static string Skipped(int number, RecordedStep step) =>
        "Assert.Skip(" + FlaUiSelector.Literal("step " + number.ToString(CultureInfo.InvariantCulture) + " has no FlaUI equivalent" + ((step.Blocker ?? FlaUiKeys.Hint(step)) is { } reason ? " (" + reason + ")" : string.Empty) + ": " + step.Render()) + ");";
}
