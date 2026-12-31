using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class Emulation
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static async Task<string> RunAsync(Window window, EmulateRequest request, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var notes = request.Reset ? await EmulationReset.RunAsync(Parts(), "; the new settings were not applied", cancellationToken).ConfigureAwait(false) : null;

            if (request.HasSettings)
                await ApplyAsync(window, request, cancellationToken).ConfigureAwait(false);

            return await DescribeAsync(cancellationToken).ConfigureAwait(false) + notes;
        }
        finally
        {
            Gate.Release();
        }
    }

    public static async Task<string?> ResetAsync(CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return await EmulationReset.RunAsync(Parts(), string.Empty, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Gate.Release();
        }
    }

    public static async Task ReleaseAsync()
    {
        try
        {
            await ResetAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (AgentException exception)
        {
            System.Diagnostics.Trace.WriteLine("WpfAgentInspector could not restore every emulated value: " + exception.Message);
        }
    }

    private static async Task ApplyAsync(Window window, EmulateRequest request, CancellationToken cancellationToken)
    {
        if (request.Theme is { } theme)
            await ApplyThemeAsync(theme, request.Replace, cancellationToken).ConfigureAwait(false);

        if (request.Culture is { } culture)
            await CultureEmulation.ApplyAsync(culture, cancellationToken).ConfigureAwait(false);

        await Ui.OnAsync(window, () => ApplyWindow(EmulatedWindows.StateOf(window), request), cancellationToken).ConfigureAwait(false);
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

    private static List<EmulationPart> Parts()
    {
        List<EmulationPart> parts =
        [
            .. CultureEmulation.Parts(),
            .. EmulatedWindows.All().Where(static state => state.IsEmulated).Select(static state => new EmulationPart(state.Label, state.Dispatcher, state.Restore, state.Settle)),
        ];

        if (ThemeEmulation.IsActive && Application.Current is { } application)
            parts.Add(new EmulationPart("theme", application.Dispatcher, ThemeEmulation.Restore));

        return parts;
    }

    private static async Task<string> DescribeAsync(CancellationToken cancellationToken)
    {
        var lines = await LinesAsync(cancellationToken).ConfigureAwait(false);

        return lines.Count is 0 ? "nothing is emulated" : string.Join("\n", lines) + "\nnext: audit_ui";
    }

    private static async Task<List<string>> LinesAsync(CancellationToken cancellationToken)
    {
        var lines = new List<string>();

        foreach (var state in EmulatedWindows.All())
        {
            if (await Ui.RunAsync(state.Dispatcher, state.Line, cancellationToken).ConfigureAwait(false) is { } line)
                lines.Add(line);
        }

        if (CultureEmulation.Line is { } culture)
            lines.Add(culture);

        if (Application.Current is { } application)
            lines.AddRange(await Ui.RunAsync(application.Dispatcher, ThemeEmulation.Lines, cancellationToken).ConfigureAwait(false));

        return lines;
    }
}
