namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class MethodCommandTests(WpfHost host)
{
    [Fact]
    public async Task ListMethods_OnTheViewModel_ListsMethodsAndCommands()
    {
        var methods = await host.TextAsync("list_methods", ("element", "#HostWindow"), ("path", "DataContext"));

        Assert.StartsWith("SampleModel  ", methods, StringComparison.Ordinal);
        Assert.Contains("Describe(String prefix, Int32 count) : String", methods, StringComparison.Ordinal);
        Assert.Contains("command SaveCommand (can execute)", methods, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvokeMethod_ConvertsArgumentsAndAnswersTheReturnValue()
    {
        var result = await host.TextAsync("invoke_method", ("element", "#HostWindow"), ("path", "DataContext"), ("method", "Describe"), ("args", "n\u001F3"));

        Assert.StartsWith("invoked SampleModel.Describe -> \"n:3 ", result, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvokeMethod_OnACommandProperty_ExecutesIt()
    {
        var result = await host.TextAsync("invoke_method", ("element", "#HostWindow"), ("path", "DataContext"), ("method", "SaveCommand"));
        var status = await host.TextAsync("get_property", ("element", "#StatusText"), ("name", "Text"));

        Assert.Equal("executed command SaveCommand", result);
        Assert.Contains("value: \"Saved ", status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvokeMethod_WithTheWrongArity_IsRefused()
    {
        var reply = await host.SendAsync("invoke_method", ("element", "#HostWindow"), ("path", "DataContext"), ("method", "Describe"), ("args", "only-one"));

        Assert.False(reply.Succeeded);
        Assert.Contains("takes 1 argument", reply.Text, StringComparison.Ordinal);
    }
}
