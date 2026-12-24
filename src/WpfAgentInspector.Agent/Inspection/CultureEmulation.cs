using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record SavedCulture(Dispatcher Dispatcher, CultureInfo Culture, CultureInfo UiCulture)
{
    public bool Restore()
    {
        CultureInfo.CurrentCulture = Culture;
        CultureInfo.CurrentUICulture = UiCulture;

        return true;
    }
}

internal static class CultureEmulation
{
    private static readonly List<SavedCulture> Threads = [];
    private static readonly List<SavedValue> Languages = [];
    private static CultureInfo? shown;

    public static string? Line => shown is { } culture && Threads.Count > 0
        ? "culture " + culture.Name + " " + culture.EnglishName + " (was " + Threads[0].UiCulture.Name + "); text already read from resx keeps its old language until its view is created again"
        : null;

    public static async Task ApplyAsync(CultureInfo culture, CancellationToken cancellationToken)
    {
        var roots = await UiRoots.AllAsync(includeHidden: true, cancellationToken).ConfigureAwait(false);

        shown = culture;

        foreach (var root in roots)
        {
            await Ui.RunAsync(root.Dispatcher, () => Switch(root, culture), cancellationToken).ConfigureAwait(false);

            if (!await Ui.RunAsync(root.Dispatcher, () => CultureInfo.CurrentUICulture.Name == culture.Name, cancellationToken).ConfigureAwait(false))
                throw AgentErrors.Unsupported("the UI thread did not keep the culture " + culture.Name, "call emulate reset=true, then switch the language in the app itself");
        }
    }

    public static async Task RestoreAsync(CancellationToken cancellationToken)
    {
        foreach (var language in Languages)
        {
            if (language.Owner is { Dispatcher.HasShutdownStarted: false } window)
                await Ui.OnAsync(window, language.Restore, cancellationToken).ConfigureAwait(false);
        }

        foreach (var thread in Threads.Where(static thread => !thread.Dispatcher.HasShutdownStarted))
            await Ui.RunAsync(thread.Dispatcher, thread.Restore, cancellationToken).ConfigureAwait(false);

        Languages.Clear();
        Threads.Clear();
        shown = null;
    }

    private static bool Switch(UiRoot root, CultureInfo culture)
    {
        if (!Threads.Exists(thread => ReferenceEquals(thread.Dispatcher, root.Dispatcher)))
            Threads.Add(new SavedCulture(root.Dispatcher, CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture));

        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;

        if (root.Visual is Window window)
            LanguageOf(window).Override(XmlLanguage.GetLanguage(culture.IetfLanguageTag));

        return true;
    }

    private static SavedValue LanguageOf(Window window)
    {
        if (Languages.Find(language => ReferenceEquals(language.Owner, window)) is { } known)
            return known;

        var saved = new SavedValue(window, FrameworkElement.LanguageProperty);

        Languages.Add(saved);

        return saved;
    }
}
