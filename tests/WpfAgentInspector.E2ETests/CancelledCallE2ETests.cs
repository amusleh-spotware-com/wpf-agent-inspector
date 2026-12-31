using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ModelContextProtocol.Protocol;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed partial class CancelledCallE2ETests(AppsFixture apps)
{
    private const int Attempts = 15;
    private const string Counted = "#ClickCount";
    private const string Reads = "Tag.Reads";

    [Fact]
    public async Task WaitFor_ACancelledCall_StopsReadingTheApp_InTheNet11AndTheFrameworkAgent()
    {
        foreach (var processId in new[] { apps.Net11, apps.Net48 })
            await AssertStopsAsync(processId.ToString(CultureInfo.InvariantCulture));
    }

    private async Task AssertStopsAsync(string app)
    {
        var quiet = await ReadsInHalfASecondAsync(app);

        var id = "wait-" + app;
        var waiting = apps.Server.Client.SendRequestAsync(
            new JsonRpcRequest { Id = new RequestId(id), Method = RequestMethods.ToolsCall, Params = new JsonObject { ["name"] = "wait_for", ["arguments"] = JsonSerializer.SerializeToNode(Args.Of(("app", app), ("element", Counted), ("property", Reads), ("equals", "-1"), ("timeoutMs", 300000))) } },
            TestContext.Current.CancellationToken);

        await UntilAsync(app, reads => reads > quiet);
        await apps.Server.Client.SendMessageAsync(
            new JsonRpcNotification { Method = NotificationMethods.CancelledNotification, Params = new JsonObject { ["requestId"] = id } },
            TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        await UntilAsync(app, reads => reads == quiet);
    }

    private async Task UntilAsync(string app, Func<int, bool> expected)
    {
        var seen = new List<int>();

        while (seen.Count < Attempts)
        {
            seen.Add(await ReadsInHalfASecondAsync(app));

            if (expected(seen[^1]))
                return;
        }

        Assert.Fail("the property was read this often in each half second: " + string.Join(", ", seen));
    }

    private async Task<int> ReadsInHalfASecondAsync(string app)
    {
        var before = await ReadAsync(app);

        await apps.CallAsync("wait_for", Args.Of(("app", app), ("element", Counted), ("gone", true), ("timeoutMs", 500)));

        return await ReadAsync(app) - before;
    }

    private async Task<int> ReadAsync(string app)
    {
        var answer = await apps.CallAsync("get_property", Args.Of(("app", app), ("element", Counted), ("name", Reads)));
        var value = Value.Match(answer);

        return value.Success ? int.Parse(value.Groups[1].Value, CultureInfo.InvariantCulture) : throw new InvalidOperationException("no value in: " + answer);
    }

    [GeneratedRegex(@"value: (\d+)")]
    private static partial Regex Value { get; }
}
