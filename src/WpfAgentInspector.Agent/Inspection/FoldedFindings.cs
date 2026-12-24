using System.Windows;
using System.Windows.Controls;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class FoldedFindings
{
    private readonly Dictionary<object, int> positions = [];
    private readonly List<string> texts = [];
    private readonly List<int> repeats = [];

    public int Uses { get; private set; }

    public int Kinds => texts.Count;

    public bool TryFold(object? key)
    {
        if (key is null || !positions.TryGetValue(key, out var position))
            return false;

        repeats[position]++;
        Uses++;

        return true;
    }

    public void Add(object? key, string text)
    {
        if (key is not null)
            positions[key] = texts.Count;

        texts.Add(text);
        repeats.Add(1);
        Uses++;
    }

    public IEnumerable<string> Lines() =>
        texts.Select((text, index) => repeats[index] > 1 ? text + " x" + repeats[index].ToString(CultureInfo.InvariantCulture) : text);
}

internal static class TemplateOwner
{
    public static Type? TypeOf(FrameworkElement element) =>
        (element.TemplatedParent is ContentPresenter { TemplatedParent: { } outer } ? outer : element.TemplatedParent)?.GetType();
}
