using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class SavedCulture(Dispatcher dispatcher)
{
    private readonly CultureInfo culture = CultureInfo.CurrentCulture;
    private readonly List<SavedValue> languages = [];
    private bool restored;

    public Dispatcher Dispatcher { get; } = dispatcher;

    public CultureInfo UiCulture { get; } = CultureInfo.CurrentUICulture;

    public bool IsHeld => !restored && !Dispatcher.HasShutdownStarted;

    public bool Show(CultureInfo wanted, Window? window)
    {
        CultureInfo.CurrentCulture = wanted;
        CultureInfo.CurrentUICulture = wanted;

        if (window is not null)
            LanguageOf(window).Override(XmlLanguage.GetLanguage(wanted.IetfLanguageTag));

        return true;
    }

    public bool Restore()
    {
        foreach (var language in languages)
            language.Restore();

        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = UiCulture;
        restored = true;

        return true;
    }

    private SavedValue LanguageOf(Window window)
    {
        if (languages.Find(language => ReferenceEquals(language.Owner, window)) is { } known)
            return known;

        var saved = new SavedValue(window, FrameworkElement.LanguageProperty);

        languages.Add(saved);

        return saved;
    }
}

internal static class CultureEmulation
{
    private static readonly List<SavedCulture> Threads = [];
    private static CultureInfo? shown;

    public static string? Line => shown is { } culture && Threads.Find(static thread => thread.IsHeld) is { } first
        ? "culture " + culture.Name + " " + culture.EnglishName + " (was " + first.UiCulture.Name + "); text already read from resx keeps its old language until its view is created again"
        : null;

    public static IEnumerable<EmulationPart> Parts() =>
        Threads.Where(static thread => thread.IsHeld).Select(static thread => new EmulationPart("culture on UI thread " + thread.Dispatcher.Thread.ManagedThreadId.ToString(CultureInfo.InvariantCulture), thread.Dispatcher, thread.Restore));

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

    private static bool Switch(UiRoot root, CultureInfo culture) => HeldOn(root.Dispatcher).Show(culture, root.Visual as Window);

    private static SavedCulture HeldOn(Dispatcher dispatcher)
    {
        if (Threads.Find(thread => thread.IsHeld && ReferenceEquals(thread.Dispatcher, dispatcher)) is { } known)
            return known;

        var saved = new SavedCulture(dispatcher);

        Threads.RemoveAll(static thread => !thread.IsHeld);
        Threads.Add(saved);

        return saved;
    }
}
