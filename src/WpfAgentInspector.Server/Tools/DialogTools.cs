using System.ComponentModel;
using ModelContextProtocol.Server;
using WpfAgentInspector.Server.Dialogs;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class DialogTools
{
    [McpServerTool(Name = "dialogs"), Description("Native dialogs the app shows - MessageBox and common file dialogs - which block its UI thread so no other tool can answer: list them with their texts and buttons, or action=click button=<text> to press one (input=<text> first types into the dialog's file-name or edit box and waits until it holds). title= picks one dialog when several are open. Works while the app is blocked.")]
    public static Task<string> Dialogs(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("list (default) or click.")] string? action = null,
        [Description("Text of the button to press, without the & accelerator: OK, Yes, No, Open, Save, Cancel.")] string? button = null,
        [Description("Text typed into the dialog's file-name or edit box before the click.")] string? input = null,
        [Description("Part of the dialog's title, to pick one when several are open.")] string? title = null) =>
        ToolBoundary.RunAsync(() => NotedAsync(gateway.Sessions, gateway.Sessions.ProcessIdOf(app), new DialogRequest(action, button, input, title)));

    private static async Task<string> NotedAsync(SessionRegistry sessions, int processId, DialogRequest request)
    {
        if (!ProcessCatalog.IsAlive(processId))
            throw await sessions.Watched.NotRunningAsync(processId, CancellationToken.None).ConfigureAwait(false);

        sessions.Watched.Sent(processId, SentCall.Describe("dialogs", new ToolArguments().Add("action", request.Action).Add("button", request.Button).Pairs));

        return await AnswerAsync(processId, request, CancellationToken.None).ConfigureAwait(false);
    }

    private static Task<string> AnswerAsync(int processId, DialogRequest request, CancellationToken cancellationToken)
    {
        var dialogs = NativeDialogs.ShownBy(processId).Where(dialog => request.Title is null || dialog.Title.Contains(request.Title, StringComparison.OrdinalIgnoreCase)).ToList();

        return (request.Action ?? "list").ToLowerInvariant() switch
        {
            "list" => Task.FromResult(NativeDialogs.Render(processId, dialogs)),
            "click" when request.Button is { Length: > 0 } button && dialogs is [var dialog, ..] => NativeDialogs.ClickAsync(dialog, button, request.Input, cancellationToken),
            "click" when dialogs is [] => throw new ServerException("InvalidArgument", "pid " + processId.ToString(CultureInfo.InvariantCulture) + " shows no dialog" + (request.Title is null ? string.Empty : " titled '" + request.Title + "'") + " to click", "call dialogs to list them"),
            _ => throw new ServerException("InvalidArgument", "dialogs takes action=list, or action=click with button=<text>", "call dialogs to see the buttons, then action=click button=<one of them>"),
        };
    }

    internal sealed record DialogRequest(string? Action, string? Button, string? Input, string? Title);
}
