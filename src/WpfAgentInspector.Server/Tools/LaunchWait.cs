using WpfAgentInspector.Protocol;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.Server.Tools;

internal static class LaunchWait
{
    public const string FailedCode = "WaitForFailed";

    private const string NoSuchProperty = "PropertyNotFound";
    private const string LastState = "last state: ";

    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Slice = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ShortestAnswer = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LongestAnswer = TimeSpan.FromSeconds(15);

    public static async Task<string> UntilShownAsync(AppSession session, LaunchedApp launched, string? selector, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (selector is not { Length: > 0 })
            return string.Empty;

        var deadline = launched.StartedAt.ToUniversalTime() + timeout;
        var reply = await ProbeAsync(session, selector, "IsVisible", deadline, cancellationToken).ConfigureAwait(false);

        while (!reply.Succeeded)
        {
            var code = CodeOf(reply.Text);

            ThrowIfFinal(session, launched, code, reply.Text, selector);

            if (code is not NoSuchProperty && DateTime.UtcNow >= deadline)
                throw Failed(session, selector, string.Create(CultureInfo.InvariantCulture, $"was not on screen within {timeout.TotalSeconds:0} s of the start - last state: {StateOf(reply.Text)}"));

            await Task.Delay(Poll, cancellationToken).ConfigureAwait(false);
            reply = await ProbeAsync(session, selector, code is NoSuchProperty ? null : "IsVisible", deadline, cancellationToken).ConfigureAwait(false);
        }

        return "\non screen: " + ElementOf(reply.Text);
    }

    private static async Task<AgentReply> ProbeAsync(AppSession session, string selector, string? property, DateTime deadline, CancellationToken cancellationToken)
    {
        var remaining = deadline - DateTime.UtcNow;
        var arguments = new ToolArguments().Add("element", selector).Add("property", property).Add("equals", property is null ? null : "True").Add("timeoutMs", (int)Math.Clamp(remaining.TotalMilliseconds, 0, Slice.TotalMilliseconds));
        var answer = TimeSpan.FromSeconds(Math.Clamp(remaining.TotalSeconds, ShortestAnswer.TotalSeconds, LongestAnswer.TotalSeconds));

        try
        {
            return await session.Client.SendAsync("wait_for", arguments.Pairs, answer, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException) when (ProcessCatalog.IsAlive(session.ProcessId))
        {
            return new AgentReply(0, false, "ERROR UiThreadBusy: the UI thread is busy and does not answer", null);
        }
    }

    private static void ThrowIfFinal(AppSession session, LaunchedApp launched, string code, string answer, string selector)
    {
        if (code is not (NoSuchProperty or "OperationFailed" or "UiThreadBusy" or "NoWindow" or "ElementNotFound" or "ElementGone" or "DispatcherGone"))
            throw Failed(session, selector, "cannot be waited for: " + MessageOf(answer));

        if (IsHandedOver(launched))
            throw ServerErrors.Launch("pid " + session.ProcessId.ToString(CultureInfo.InvariantCulture) + " handed over to a new process of the app", "none - launch follows the new process");
    }

    private static bool IsHandedOver(LaunchedApp launched)
    {
        using var successor = Launcher.Relaunched(launched)?.Process;

        return successor is not null && ProcessCatalog.HasWpfWindow(successor.Id);
    }

    private static ServerException Failed(AppSession session, string selector, string reason)
    {
        var app = "app=" + session.ProcessId.ToString(CultureInfo.InvariantCulture);

        return new ServerException(FailedCode, "waitFor=" + selector + " " + reason + "; " + session.Label + " keeps running", "call find_elements " + app + " query=<word> to see what the app shows, then wait_for " + app + " element=<selector>; do not launch it again");
    }

    internal static string CodeOf(string answer) =>
        answer.StartsWith("ERROR ", StringComparison.Ordinal) && answer.IndexOf(':', StringComparison.Ordinal) is > 6 and var end ? answer[6..end] : string.Empty;

    internal static string MessageOf(string answer)
    {
        var start = answer.IndexOf(": ", StringComparison.Ordinal);
        var end = answer.IndexOf("\nremedy: ", StringComparison.Ordinal);

        return answer[(start < 0 ? 0 : start + 2)..(end < 0 ? answer.Length : end)];
    }

    internal static string StateOf(string answer)
    {
        var message = MessageOf(answer);
        var state = message.IndexOf(LastState, StringComparison.Ordinal);

        return state < 0 ? message : message[(state + LastState.Length)..];
    }

    internal static string ElementOf(string answer) => MessageOf(answer).Replace(" .IsVisible = True", string.Empty, StringComparison.Ordinal);
}
