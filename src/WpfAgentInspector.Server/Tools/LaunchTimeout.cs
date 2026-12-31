namespace WpfAgentInspector.Server.Tools;

internal sealed record LaunchTimeout(int Asked)
{
    private const int Shortest = 5;
    private const int Longest = 300;

    private int Used => Math.Clamp(Asked, Shortest, Longest);

    public TimeSpan Value => TimeSpan.FromSeconds(Used);

    public string Noted(string answer) => Asked == Used
        ? answer
        : answer + string.Create(CultureInfo.InvariantCulture, $"\ntimeoutSeconds={Asked} {(Asked > Used ? "capped at" : "raised to")} {Used}");

    public async Task<string> RunAsync(Func<Task<string>> launch)
    {
        var answer = await ToolBoundary.RunAsync(async () => Noted(await launch().ConfigureAwait(false))).ConfigureAwait(false);

        return answer.StartsWith("ERROR ", StringComparison.Ordinal) ? Noted(answer) : answer;
    }
}
