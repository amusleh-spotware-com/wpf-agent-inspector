extern alias agent;

using agent::WpfAgentInspector.Agent.Diagnostics;

namespace WpfAgentInspector.UnitTests;

public sealed class AppFramesTests
{
    [Fact]
    public void Caller_NamesTheAppMethod_NotTheLambdaTheCompilerMade()
    {
        var direct = AppFrames.Caller();
        var nested = new[] { 1 }.Select(static _ => AppFrames.Caller()).Single();

        Assert.StartsWith("AppFramesTests.Caller_NamesTheAppMethod_NotTheLambdaTheCompilerMade", direct, StringComparison.Ordinal);
        Assert.StartsWith("AppFramesTests.Caller_NamesTheAppMethod_NotTheLambdaTheCompilerMade", nested, StringComparison.Ordinal);
    }

    [Fact]
    public void Caller_StartsAtThePropertySetter_NotAtTheHelperThatRaisesTheChange()
    {
        var probe = new Probe { Value = 1 };

        Assert.StartsWith("Probe.set_Value < AppFramesTests.Caller_StartsAtThePropertySetter", probe.Caller, StringComparison.Ordinal);
    }

    private sealed class Probe
    {
        public string Caller { get; private set; } = string.Empty;

        public int Value
        {
            get;
            set
            {
                field = value;
                Raise();
            }
        }

        private void Raise() => Caller = AppFrames.Caller();
    }
}
