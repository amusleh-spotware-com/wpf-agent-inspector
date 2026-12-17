namespace WpfAgentInspector.Server.Updates;

internal sealed record UpdateRequest(ReleaseVersion Running, string StatePath, string Endpoint, TimeSpan Window);

internal static class UpdateCheck
{
    public const string DefaultEndpoint = "https://github.com/amusleh-spotware-com/wpf-agent-inspector/releases/latest";

    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(3);

    public static async Task<ReleaseVersion?> RunAsync(UpdateRequest request, CancellationToken cancellationToken)
    {
        if (await ReadAsync(request.StatePath, cancellationToken).ConfigureAwait(false) is { } cached && DateTimeOffset.UtcNow - cached.CheckedUtc < request.Window)
            return cached.Latest;

        var latest = await LatestAsync(request, cancellationToken).ConfigureAwait(false);

        await SaveAsync(request.StatePath, new UpdateState(DateTimeOffset.UtcNow, latest), cancellationToken).ConfigureAwait(false);

        return latest;
    }

    public static string? Notice(ReleaseVersion running, ReleaseVersion? latest) =>
        latest is { } published && published.IsNewerThan(running)
            ? "UPDATE wpf-agent-inspector " + running + " -> " + published + " is available - run: dotnet tool update -g WpfAgentInspector"
            : null;

    public static ReleaseVersion? Tag(Uri? location)
    {
        if (location is null)
            return null;

        var text = location.OriginalString.AsSpan();
        var slash = text.LastIndexOf('/');

        return ReleaseVersion.TryParse(slash < 0 ? text : text[(slash + 1)..], out var version) ? version : null;
    }

    private static async Task<ReleaseVersion?> LatestAsync(UpdateRequest request, CancellationToken cancellationToken)
    {
        try
        {
            using var handler = new SocketsHttpHandler { AllowAutoRedirect = false };
            using var client = new HttpClient(handler) { Timeout = Deadline };
            using var message = new HttpRequestMessage(HttpMethod.Head, new Uri(request.Endpoint, UriKind.Absolute));

            message.Headers.UserAgent.ParseAdd("wpf-agent-inspector/" + request.Running);

            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

            return Tag(response.Headers.Location);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested && exception is HttpRequestException or OperationCanceledException or UriFormatException or InvalidOperationException)
        {
            return null;
        }
    }

    private static async Task<UpdateState?> ReadAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return File.Exists(path) && UpdateState.TryParse(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false), out var state) ? state : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static async Task SaveAsync(string path, UpdateState state, CancellationToken cancellationToken)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, state.Render(), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}

internal readonly record struct UpdateState(DateTimeOffset CheckedUtc, ReleaseVersion? Latest)
{
    public string Render() => CheckedUtc.ToString("O", CultureInfo.InvariantCulture) + "|" + (Latest?.ToString() ?? "-");

    public static bool TryParse(string text, out UpdateState state)
    {
        state = default;

        var bar = text.IndexOf('|');

        if (bar < 0 || !DateTimeOffset.TryParse(text.AsSpan(0, bar), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var checkedUtc))
            return false;

        state = new UpdateState(checkedUtc, ReleaseVersion.TryParse(text.AsSpan(bar + 1), out var latest) ? latest : null);

        return true;
    }
}
