using System.Runtime.CompilerServices;
using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class Emulation
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly ConditionalWeakTable<Window, WindowEmulation> States = new();
    private static readonly List<WeakReference<Window>> Windows = [];

    public static async Task<string> RunAsync(Window window, EmulateRequest request, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var reset = request.Reset && await ResetAsync(cancellationToken).ConfigureAwait(false);

            if (request.HasSettings)
                await ApplyAsync(window, request, cancellationToken).ConfigureAwait(false);

            return reset && !request.HasSettings
                ? "reset, every emulated value is back to its original: " + await Ui.OnAsync(window, () => Describe.Node(window), cancellationToken).ConfigureAwait(false)
                : await DescribeAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Gate.Release();
        }
    }

    public static async Task ReleaseAsync()
    {
        await Gate.WaitAsync().ConfigureAwait(false);

        try
        {
            await ResetAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException or AgentException)
        {
        }
        finally
        {
            Gate.Release();
        }
    }

    private static async Task ApplyAsync(Window window, EmulateRequest request, CancellationToken cancellationToken)
    {
        if (request.Theme is { } theme)
            await ApplyThemeAsync(theme, request.Replace, cancellationToken).ConfigureAwait(false);

        if (request.Culture is { } culture)
            await CultureEmulation.ApplyAsync(culture, cancellationToken).ConfigureAwait(false);

        await Ui.OnAsync(window, () => ApplyWindow(StateOf(window), request), cancellationToken).ConfigureAwait(false);
    }

    private static Task<bool> ApplyThemeAsync(string theme, string? replace, CancellationToken cancellationToken) =>
        Application.Current is { } application
            ? Ui.RunAsync(application.Dispatcher, () => ThemeEmulation.Apply(application.Resources, theme, replace), cancellationToken)
            : throw AgentErrors.Unsupported("the app has no Application object, so no application theme to replace", "call set_resource element=<window> key=<brush> value=<colour> instead");

    private static bool ApplyWindow(WindowEmulation state, EmulateRequest request)
    {
        if (request.Width is not null || request.Height is not null)
            state.Resize(request.Width, request.Height);

        if (request.Scale is { } scale)
            state.Scale(scale);

        if (request.Text is { } growth)
            state.Lengthen(growth);

        return true;
    }

    private static WindowEmulation StateOf(Window window)
    {
        if (States.TryGetValue(window, out var known))
            return known;

        Windows.Add(new WeakReference<Window>(window));

        return States.GetValue(window, static created => new WindowEmulation(created));
    }

    private static async Task<bool> ResetAsync(CancellationToken cancellationToken)
    {
        var any = (await LinesAsync(cancellationToken).ConfigureAwait(false)).Count > 0;

        await CultureEmulation.RestoreAsync(cancellationToken).ConfigureAwait(false);

        foreach (var window in Alive())
            await Ui.OnAsync(window, StateOf(window).Restore, cancellationToken).ConfigureAwait(false);

        if (Application.Current is { } application)
            await Ui.RunAsync(application.Dispatcher, ThemeEmulation.Restore, cancellationToken).ConfigureAwait(false);

        return any;
    }

    private static async Task<string> DescribeAsync(CancellationToken cancellationToken)
    {
        var lines = await LinesAsync(cancellationToken).ConfigureAwait(false);

        return lines.Count is 0 ? "nothing is emulated" : string.Join("\n", lines) + "\nnext: audit_ui";
    }

    private static async Task<List<string>> LinesAsync(CancellationToken cancellationToken)
    {
        var lines = new List<string>();

        foreach (var window in Alive())
        {
            if (await Ui.OnAsync(window, StateOf(window).Line, cancellationToken).ConfigureAwait(false) is { } line)
                lines.Add(line);
        }

        if (CultureEmulation.Line is { } culture)
            lines.Add(culture);

        if (Application.Current is { } application)
            lines.AddRange(await Ui.RunAsync(application.Dispatcher, ThemeEmulation.Lines, cancellationToken).ConfigureAwait(false));

        return lines;
    }

    private static List<Window> Alive()
    {
        Windows.RemoveAll(static reference => !reference.TryGetTarget(out var window) || window.Dispatcher.HasShutdownStarted);

        return [.. Windows.Select(static reference => reference.TryGetTarget(out var window) ? window : null).OfType<Window>()];
    }
}
