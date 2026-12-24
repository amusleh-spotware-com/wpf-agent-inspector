using System.Windows;
using System.Windows.Media;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record ColorUse(Type Owner, Type Part, DependencyProperty Property, BaseValueSource Source);

internal sealed class ColorReport
{
    private const int UseLimit = 6;

    private readonly Dictionary<Color, FoldedFindings> offTheme = [];
    private readonly HashSet<Color> bound = [];

    public void Learn(Color color) => bound.Add(color);

    public void Add(Color color, FrameworkElement element, DependencyProperty property)
    {
        if (!offTheme.TryGetValue(color, out var uses))
            offTheme[color] = uses = new FoldedFindings();

        var source = DependencyPropertyHelper.GetValueSource(element, property).BaseValueSource;
        var key = TemplateOwner.TypeOf(element) is { } owner ? new ColorUse(owner, element.GetType(), property, source) : null;

        if (!uses.TryFold(key))
            uses.Add(key, Handles.Label(element) + " " + element.GetType().Name + "." + property.Name + " " + source);
    }

    public List<KeyValuePair<Color, FoldedFindings>> OffTheme() =>
        [.. offTheme.Where(pair => !bound.Contains(pair.Key)).OrderByDescending(static pair => pair.Value.Uses)];

    public static string Line(KeyValuePair<Color, FoldedFindings> pair) =>
        "  " + pair.Key.ToString(CultureInfo.InvariantCulture) + " x" + pair.Value.Uses.ToString(CultureInfo.InvariantCulture) + ": " + string.Join(", ", pair.Value.Lines().Take(UseLimit)) + (pair.Value.Kinds > UseLimit ? ", ..." : string.Empty);
}
