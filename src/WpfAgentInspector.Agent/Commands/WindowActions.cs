using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Provider;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class WindowActions
{
    private static readonly TimeSpan ClosePatience = TimeSpan.FromSeconds(1);

    public static async Task<string> CloseAsync(Window window, CancellationToken cancellationToken)
    {
        var closing = await Ui.OnAsync(window, () => new PostedClose("close " + Describe.Short(window), window.Dispatcher.InvokeAsync(() => StaysOpen(window)).Task), cancellationToken).ConfigureAwait(false);

        return closing.Done + await OutcomeAsync(closing.StaysOpen, cancellationToken).ConfigureAwait(false);
    }

    public static void Apply(object target, string action)
    {
        var window = target as Window ?? throw NotAWindow(target, action);

        window.SetCurrentValue(Window.WindowStateProperty, action switch
        {
            "maximize" => WindowState.Maximized,
            "minimize" => WindowState.Minimized,
            _ => WindowState.Normal,
        });
    }

    public static void Apply(IWindowProvider provider, string action)
    {
        switch (action)
        {
            case "close":
                provider.Close();
                break;
            case "maximize":
                provider.SetVisualState(WindowVisualState.Maximized);
                break;
            case "minimize":
                provider.SetVisualState(WindowVisualState.Minimized);
                break;
            default:
                provider.SetVisualState(WindowVisualState.Normal);
                break;
        }
    }

    private static bool StaysOpen(Window window)
    {
        window.Close();

        return PresentationSource.FromVisual(window) is not null;
    }

    private static async Task<string> OutcomeAsync(Task<bool> staysOpen, CancellationToken cancellationToken)
    {
        try
        {
            return await Deadlines.WithinAsync(staysOpen, ClosePatience, cancellationToken).ConfigureAwait(false) ? "\nstill open - its Closing handler cancelled the close" : string.Empty;
        }
        catch (TimeoutException) when (!staysOpen.IsCompleted)
        {
            _ = staysOpen.ContinueWith(static task => _ = task.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

            return "\nstill closing - a prompt or a slow Closing handler holds it";
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or OperationCanceledException))
        {
            throw AgentErrors.Failed("the app's own code threw " + exception.GetType().Name + " while the window closed: " + exception.Message, "fix its Closing or Closed handler; app_info shows whether the window is still open");
        }
    }

    private static AgentException NotAWindow(object target, string action)
    {
        var owner = target is DependencyObject dependency ? Window.GetWindow(dependency) : null;

        return owner is null
            ? AgentErrors.Unsupported(Describe.Short(target) + " is not a window", "call app_info for the windows and their eN ids")
            : AgentErrors.Unsupported(Describe.Short(target) + " is not a window - it is inside " + Describe.Short(owner), "interact action=" + action + " element=" + Handles.Label(owner));
    }

    private sealed record PostedClose(string Done, Task<bool> StaysOpen);
}
