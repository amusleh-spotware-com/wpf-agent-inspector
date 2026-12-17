using System.IO;
using System.Net;
using WpfAgentInspector.Server.Updates;

namespace WpfAgentInspector.UnitTests;

public sealed class UpdateCheckTests
{
    [Fact]
    public void Notice_ForANewerRelease_TellsTheUserHowToUpdate()
    {
        var notice = UpdateCheck.Notice(new ReleaseVersion(0, 1, 0, string.Empty), new ReleaseVersion(0, 2, 0, string.Empty));

        Assert.Equal("UPDATE wpf-agent-inspector 0.1.0 -> 0.2.0 is available - run: dotnet tool update -g WpfAgentInspector", notice);
    }

    [Fact]
    public void Notice_ForTheSameOrAnOlderRelease_IsNull()
    {
        Assert.Null(UpdateCheck.Notice(new ReleaseVersion(0, 2, 0, string.Empty), new ReleaseVersion(0, 2, 0, string.Empty)));
        Assert.Null(UpdateCheck.Notice(new ReleaseVersion(0, 2, 0, string.Empty), null));
    }

    [Fact]
    public void Tag_ReadsTheVersionFromTheReleaseRedirect() =>
        Assert.Equal(new ReleaseVersion(1, 4, 2, string.Empty), UpdateCheck.Tag(new Uri("https://github.com/amusleh-spotware-com/wpf-agent-inspector/releases/tag/v1.4.2")));

    [Fact]
    public async Task RunAsync_ReadsTheRedirectOfTheLatestRelease_AndCachesIt()
    {
        var state = Path.Combine(Path.GetTempPath(), "wpf-agent-inspector-tests", Guid.NewGuid().ToString("N"), "update");
        using var listener = Serve(out var url);
        var request = new UpdateRequest(new ReleaseVersion(0, 1, 0, string.Empty), state, url, TimeSpan.FromHours(1));

        var first = await UpdateCheck.RunAsync(request, TestContext.Current.CancellationToken);
        var cached = await UpdateCheck.RunAsync(request with { Endpoint = "http://127.0.0.1:1/unreachable" }, TestContext.Current.CancellationToken);

        Assert.Equal(new ReleaseVersion(9, 8, 7, string.Empty), first);
        Assert.Equal(first, cached);
        Assert.StartsWith(DateTime.UtcNow.Year.ToString(System.Globalization.CultureInfo.InvariantCulture), await File.ReadAllTextAsync(state, TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_UnreachableEndpoint_AnswersNullWithoutThrowing()
    {
        var state = Path.Combine(Path.GetTempPath(), "wpf-agent-inspector-tests", Guid.NewGuid().ToString("N"), "update");
        var request = new UpdateRequest(new ReleaseVersion(0, 1, 0, string.Empty), state, "http://127.0.0.1:1/unreachable", TimeSpan.FromHours(1));

        Assert.Null(await UpdateCheck.RunAsync(request, TestContext.Current.CancellationToken));
    }

    private static HttpListener Serve(out string url)
    {
        var port = Random.Shared.Next(41000, 49000);
        var listener = new HttpListener();

        url = "http://127.0.0.1:" + port.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/releases/latest/";
        listener.Prefixes.Add(url);
        listener.Start();
        _ = Task.Run(async () =>
        {
            var context = await listener.GetContextAsync();

            context.Response.StatusCode = 302;
            context.Response.RedirectLocation = "https://github.com/amusleh-spotware-com/wpf-agent-inspector/releases/tag/v9.8.7";
            context.Response.Close();
        });

        return listener;
    }
}
