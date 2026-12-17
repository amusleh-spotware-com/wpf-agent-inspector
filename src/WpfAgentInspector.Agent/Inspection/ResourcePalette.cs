using System.Collections;
using System.Windows;
using System.Windows.Media;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class ResourcePalette
{
    private const int MergeDepth = 8;

    private readonly HashSet<Color> colors = [];
    private readonly HashSet<ResourceDictionary> seen = [];

    public static ResourcePalette OfApplication()
    {
        var palette = new ResourcePalette();

        if (Application.Current?.Resources is { } resources)
            palette.Add(resources);

        return palette;
    }

    public int Count => colors.Count;

    public bool Contains(Color color) => color.A is 0 || colors.Contains(color);

    public void Add(ResourceDictionary dictionary) => Add(dictionary, 0);

    private void Add(ResourceDictionary dictionary, int depth)
    {
        if (depth > MergeDepth || !seen.Add(dictionary))
            return;

        foreach (var value in RealizedValues(dictionary))
            AddValue(value);

        foreach (var merged in dictionary.MergedDictionaries)
            Add(merged, depth + 1);
    }

    private void AddValue(object? value)
    {
        switch (value)
        {
            case Color color:
                colors.Add(color);
                break;
            case SolidColorBrush brush:
                colors.Add(brush.Color);
                break;
            case GradientBrush gradient:
                foreach (var stop in gradient.GradientStops)
                    colors.Add(stop.Color);
                break;
        }
    }

    public void AddAncestors(object scope)
    {
        for (var node = scope as DependencyObject; node is not null; node = TreeChildren.Parent(node))
        {
            if (node is FrameworkElement element)
                AddExisting(element);
        }
    }

    public void AddExisting(FrameworkElement element)
    {
        if (ResourceValues.Existing(element) is { } resources)
            Add(resources);
    }

    private static IEnumerable<object?> RealizedValues(ResourceDictionary dictionary) => ResourceValues.Created(dictionary);
}
